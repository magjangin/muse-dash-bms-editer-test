using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace bms_editer.Services;

// 자동 저장 한 벌에 같이 적어 두는 것.
//
// BasePath 가 핵심이다. BmsWriter 는 넘겨받은 저장 경로를 기준으로 키음 상대 경로를 만드는데,
// 자동 저장 폴더를 기준으로 쓰면 복구했을 때 키음이 하나도 안 붙는다. 그래서 내용은 원본 차트 경로를
// 기준으로 만들고, 복구할 때도 같은 기준으로 읽는다.
public sealed record AutoSaveMeta(
    string? OriginalPath,
    string BasePath,
    DateTime SavedAtUtc,
    int NoteCount,
    int CodePage,
    bool HasBom,
    string Title,
    int SchemaVersion = 1);

public sealed record AutoSaveEntry(string Id, string Folder, string ChartFile, AutoSaveMeta Meta);

// 자동 저장과 저장 전 백업을 사용자 폴더에 쌓는 곳.
//
// 정상적으로 저장하거나 "저장 안 함"으로 닫으면 그 문서의 자동 저장을 지운다.
// 그래서 **다음 실행 때 남아 있는 것은 곧 비정상 종료의 증거**다.
//
// 다른 창에서 같은 앱을 띄워 둔 경우가 있어서, 작업 중인 폴더는 잠금 파일을 쥐고 있다.
// 프로세스가 죽으면 운영체제가 잠금을 풀어 주므로 "쥐고 있지 않은 폴더"만 복구 대상이다.
public sealed class AutoSaveStore : IDisposable
{
    public const int MaxGenerations = 5;
    public const int MaxBackups = 10;

    private const string MetaFileName = "meta.json";
    private const string LockFileName = "session.lock";
    private const string OriginalBackupName = "original.bms";

    private readonly object _gate = new();
    private string _sessionId = NewSessionId();
    private FileStream? _sessionLock;
    private bool _disposed;

    public AutoSaveStore(string? dataRoot = null)
    {
        DataRoot = dataRoot ?? DefaultDataRoot;
    }

    public static string DefaultDataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        CrashLog.AppDataFolderName);

    public string DataRoot { get; }

    public string AutoSaveRoot => Path.Combine(DataRoot, "autosave");

    public string BackupRoot => Path.Combine(DataRoot, "backups");

    public string CurrentSessionId
    {
        get
        {
            lock (_gate)
                return _sessionId;
        }
    }

    // 키음 상대 경로의 기준이 될 경로. 아직 저장한 적 없는 문서는 자동 저장 폴더를 기준으로 삼는다.
    public string BasePathFor(string? originalPath)
    {
        lock (_gate)
            return originalPath ?? Path.Combine(AutoSaveRoot, _sessionId, "untitled.bms");
    }

    // sessionId 는 내용을 만들 때 읽어 둔 값이다. 뒤에서 쓰는 사이에 문서가 바뀌었으면 쓰지 않는다.
    public void Write(string sessionId, string content, AutoSaveMeta meta)
    {
        lock (_gate)
        {
            if (_disposed || sessionId != _sessionId)
                return;

            var folder = Path.Combine(AutoSaveRoot, sessionId);
            Directory.CreateDirectory(folder);
            EnsureSessionLock(folder);

            var stamp = meta.SavedAtUtc.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            WriteAtomic(Path.Combine(folder, stamp + ".bms"), content);
            WriteAtomic(Path.Combine(folder, MetaFileName), JsonSerializer.Serialize(meta));
            PruneOldest(ChartFiles(folder), MaxGenerations);
        }
    }

    // 지금 문서의 자동 저장을 지우고 다음 문서를 새로 시작한다.
    public void DiscardCurrent()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            ReleaseSessionLock();
            TryDeleteDirectory(Path.Combine(AutoSaveRoot, _sessionId));
            _sessionId = NewSessionId();
        }
    }

    // 복구한 문서는 그 자동 저장을 이어서 쓴다. 복구 직후에 또 죽어도 복구 지점이 남아 있어야 한다.
    public void Adopt(AutoSaveEntry entry)
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            // 새 세션 락을 먼저 잡은 뒤에 이전 세션을 정리해 실패 시 상태가 꼬이지 않게 한다.
            Directory.CreateDirectory(entry.Folder);
            var newLock = new FileStream(
                Path.Combine(entry.Folder, LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

            var oldSessionId = _sessionId;
            ReleaseSessionLock();
            _sessionLock = newLock;
            _sessionId = entry.Id;

            if (!string.Equals(oldSessionId, entry.Id, StringComparison.Ordinal))
                TryDeleteDirectory(Path.Combine(AutoSaveRoot, oldSessionId));
        }
    }

    // 복구할 수 있는 것, 최근 것부터. 다른 창이 쓰고 있는 폴더와 읽을 수 없는 폴더는 뺀다.
    public IReadOnlyList<AutoSaveEntry> FindRecoverable()
    {
        lock (_gate)
        {
            if (!Directory.Exists(AutoSaveRoot))
                return Array.Empty<AutoSaveEntry>();

            var entries = new List<AutoSaveEntry>();
            foreach (var folder in Directory.EnumerateDirectories(AutoSaveRoot))
            {
                var id = Path.GetFileName(folder);
                if (id == _sessionId || IsLocked(folder))
                    continue;

                if (TryReadEntry(id, folder) is { } entry)
                    entries.Add(entry);
                else
                    PruneIfAbandoned(folder);
            }

            return entries.OrderByDescending(e => e.Meta.SavedAtUtc).ToArray();
        }
    }

    public void Delete(AutoSaveEntry entry)
    {
        lock (_gate)
        {
            if (string.Equals(entry.Id, _sessionId, StringComparison.Ordinal))
            {
                DiscardCurrent();
                return;
            }

            TryDeleteDirectory(entry.Folder);
        }
    }

    // 저장으로 덮어쓰기 직전의 파일을 세대별로 남긴다. 곡 폴더는 .bak 하나로 깨끗하게 둔다.
    //
    // 열었을 때의 원본은 따로 하나 둔다. 세대가 밀려 사라져도 가장 되돌리고 싶어지는 것이 그것이다.
    // 백업에 실패해도 저장은 계속한다. 사용자가 누른 것은 저장이다.
    public void BackupBeforeSave(string filePath, bool isFirstSave)
    {
        try
        {
            if (!File.Exists(filePath))
                return;

            var folder = BackupFolderFor(filePath);
            Directory.CreateDirectory(folder);

            if (isFirstSave)
                SafeCopy(filePath, Path.Combine(folder, OriginalBackupName));

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            SafeCopy(filePath, Path.Combine(folder, stamp + ".bms"));

            PruneOldest(
                Directory.EnumerateFiles(folder, "*.bms")
                    .Where(f => !string.Equals(Path.GetFileName(f), OriginalBackupName, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.Ordinal)
                    .ToArray(),
                MaxBackups);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"백업 실패: {ex.Message}");
        }
    }

    public string BackupFolderFor(string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);

        // 이름이 같은 차트가 곡 폴더마다 있으므로 전체 경로의 해시를 붙여 나눈다.
        // 지나치게 긴 파일명이 Windows 경로 길이 한도를 넘지 않도록 앞 40자까지만 접두사로 쓴다.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant()));
        var rawName = Path.GetFileNameWithoutExtension(fullPath);
        var safeName = rawName.Length > 40 ? rawName[..40].TrimEnd(' ', '.') : rawName;
        if (string.IsNullOrEmpty(safeName))
            safeName = "chart";
        return Path.Combine(BackupRoot, $"{safeName}-{Convert.ToHexString(hash, 0, 4)}");
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            ReleaseSessionLock();
        }
    }

    private void EnsureSessionLock(string folder)
    {
        _sessionLock ??= new FileStream(
            Path.Combine(folder, LockFileName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private void ReleaseSessionLock()
    {
        _sessionLock?.Dispose();
        _sessionLock = null;
    }

    private static bool IsLocked(string folder)
    {
        var path = Path.Combine(folder, LockFileName);
        if (!File.Exists(path))
            return false;

        try
        {
            EnsureNotReadOnly(path);
            using var probe = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static AutoSaveEntry? TryReadEntry(string id, string folder)
    {
        try
        {
            // 가장 최근 것이 0 바이트면(디스크가 가득 참, 바이러스 백신이 잘라 냄) 그 앞의 성한 것을 쓴다.
            // 예전에는 빈 파일을 복구해 노트가 하나도 없는 문서가 열렸고, 성한 옛 판은 그대로 묻혔다.
            var chart = ChartFiles(folder).LastOrDefault(IsNonEmptyFile);
            if (chart is null)
                return null;

            // "{}" 처럼 형식만 맞고 칸이 빈 meta 도 깨진 것으로 본다(BasePath 가 없으면 키음 기준을 못 잡는다).
            var meta = TryReadMeta(Path.Combine(folder, MetaFileName));
            if (meta is null || string.IsNullOrEmpty(meta.BasePath))
                meta = FallbackMeta(folder, chart);
            return new AutoSaveEntry(id, folder, chart, meta);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal const long MaxMetaBytes = 64 * 1024;

    private static bool IsNonEmptyFile(string path)
    {
        try
        {
            return new FileInfo(path).Length > 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static AutoSaveMeta? TryReadMeta(string metaPath)
    {
        try
        {
            if (!File.Exists(metaPath))
                return null;

            // meta.json 은 수백 바이트다. 부풀어 오른 파일은 깨진 것으로 보고 FallbackMeta 로 살린다.
            if (new FileInfo(metaPath).Length > MaxMetaBytes)
                return null;

            return JsonSerializer.Deserialize<AutoSaveMeta>(File.ReadAllText(metaPath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    // 차트는 남았는데 meta.json 이 없거나 깨진 경우(첫 자동 저장에서 차트만 쓰고 죽음, 디스크 오류).
    // 예전에는 이런 폴더를 복구 목록에서 빼서 작업이 조용히 사라졌다(v0.1.8).
    // 원본 경로를 모르므로 "제목 없음"으로 살린다. 노트는 그대로이고, 키음은 폴더를 다시 잡아 주면 된다.
    private static AutoSaveMeta FallbackMeta(string folder, string chart)
    {
        var savedAt = File.GetLastWriteTimeUtc(chart);
        return new AutoSaveMeta(
            OriginalPath: null,
            BasePath: Path.Combine(folder, "untitled.bms"),
            SavedAtUtc: savedAt,
            NoteCount: -1, // 모름. 복구 질문 창에 "알 수 없음"으로 보인다.
            CodePage: Encoding.UTF8.CodePage,
            HasBom: false,
            Title: "");
    }

    // 쥐고 있는 창이 없고 차트도 없는 폴더(첫 쓰기 전에 죽음)는 복구할 것이 없다.
    // 남겨 두면 실행마다 훑는 폴더만 쌓이므로 하루 지난 것은 치운다.
    public static readonly TimeSpan AbandonedFolderAge = TimeSpan.FromDays(1);

    private static void PruneIfAbandoned(string folder)
    {
        try
        {
            if (Directory.EnumerateFiles(folder, "*.bms").Any())
                return;

            if (Directory.GetLastWriteTimeUtc(folder) < DateTime.UtcNow - AbandonedFolderAge)
                TryDeleteDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"빈 자동 저장 폴더 정리 실패: {ex.Message}");
        }
    }

    // 파일 이름이 시각이라 이름순이 곧 시간순이다.
    private static string[] ChartFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*.bms").OrderBy(f => f, StringComparer.Ordinal).ToArray();

    private static void PruneOldest(string[] oldestFirst, int keep)
    {
        for (var i = 0; i < oldestFirst.Length - keep; i++)
        {
            try
            {
                File.Delete(oldestFirst[i]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"오래된 파일 정리 실패: {ex.Message}");
            }
        }
    }

    private static void WriteAtomic(string path, string content)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(content);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            EnsureNotReadOnly(path);
            MoveWithRetry(temp, path);
            temp = null;
        }
        finally
        {
            if (temp is not null)
            {
                try { File.Delete(temp); }
                catch { /* 임시 파일 정리 실패 무시 */ }
            }
        }
    }

    private static void SafeCopy(string source, string destination)
    {
        EnsureNotReadOnly(destination);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                File.Copy(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < 2 && (ex is IOException or UnauthorizedAccessException))
            {
                EnsureNotReadOnly(destination);
                System.Threading.Thread.Sleep((attempt + 1) * 30);
            }
        }
    }

    private static void MoveWithRetry(string source, string destination)
    {
        EnsureNotReadOnly(destination);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < 2 && (ex is IOException or UnauthorizedAccessException))
            {
                EnsureNotReadOnly(destination);
                System.Threading.Thread.Sleep((attempt + 1) * 30);
            }
        }
    }

    private static void EnsureNotReadOnly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var attr = File.GetAttributes(path);
                if ((attr & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(path, attr & ~FileAttributes.ReadOnly);
            }
        }
        catch
        {
            // 속성 변경 실패 무시
        }
    }

    private static void TryDeleteDirectory(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"자동 저장 정리 실패: {ex.Message}");
        }
    }

    private static string NewSessionId() => Guid.NewGuid().ToString("N");
}
