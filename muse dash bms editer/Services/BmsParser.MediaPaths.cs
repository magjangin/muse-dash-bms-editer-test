using System;
using System.Collections.Generic;
using System.IO;

namespace bms_editer.Services;

public static partial class BmsParser
{
    private const int MaxMediaSearchDepth = 3;
    private const int MaxMediaSearchFiles = 100_000;

    private static Dictionary<string, string> BuildFileNameIndex(string directory)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(directory))
            return index;

        var normalizedDirectory = Path.TrimEndingDirectorySeparator(directory);

        // 권한 없는 폴더(드라이브 맨 위의 System Volume Information 등) 하나 때문에 차트를 못 열면 안 된다.
        // 깊이와 개수도 막아 둔다. 드라이브 맨 위에 둔 차트를 열면 디스크 전체를 훑게 된다.
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MaxRecursionDepth = MaxMediaSearchDepth,
            AttributesToSkip = 0,
        };

        var scanned = 0;
        foreach (var path in Directory.EnumerateFiles(directory, "*", options))
        {
            if (++scanned > MaxMediaSearchFiles)
                break;

            var fileName = Path.GetFileName(path);
            var isTopLevel = string.Equals(Path.GetDirectoryName(path), normalizedDirectory, StringComparison.OrdinalIgnoreCase);
            if (!index.ContainsKey(fileName) || isTopLevel)
                index[fileName] = path;
        }

        return index;
    }

    // 차트 하나를 여는 동안 쓰는 파일 확인 창구.
    //
    // 예전에는 #WAV 한 줄마다 File.Exists 를 불렀고, 인코딩을 가릴 때(CP932·CP949 각각)도 같은 확인을 되풀이했다.
    // 뮤즈 대시 차트는 씬 폴더 열두 개에 나뉜 키음을 천 개 넘게 적어 두는 일이 흔해서, 열기 시간의 3분의 2가 이 확인이었다.
    // 이제 같은 폴더를 여러 번 물으면 그 폴더의 파일 이름을 한 번만 나열해 두고 거기서 찾는다.
    internal sealed class MediaLookup(string directory)
    {
        // 이만큼까지는 그냥 하나씩 묻는다. 키음 몇 개짜리 차트를 파일이 수만 개인 폴더(다운로드 등)에서
        // 열 때 폴더 전체를 나열하면 오히려 느리다.
        private const int DirectChecksBeforeListing = 3;

        private readonly Dictionary<string, FolderNames> _folders = new(StringComparer.OrdinalIgnoreCase);

        public string Directory { get; } = directory;

        // 하위 폴더까지 훑은 파일 이름 색인. 적힌 자리에 없을 때만 만든다.
        public Lazy<Dictionary<string, string>> Index { get; } = new(() => BuildFileNameIndex(directory));

        // File.Exists(fullPath) 와 같은 답을 준다. 절대 경로만 받는다.
        public bool Exists(string fullPath)
        {
            var folder = Path.GetDirectoryName(fullPath);
            var name = Path.GetFileName(fullPath);

            // Windows 는 8.3 짧은 이름(KEYSOU~1.WAV)도 받아 주는데 폴더를 나열하면 긴 이름만 나온다.
            if (string.IsNullOrEmpty(folder) || name.Length == 0 || name.Contains('~'))
                return File.Exists(fullPath);

            if (!_folders.TryGetValue(folder, out var names))
                _folders[folder] = names = new FolderNames();

            return names.TryList(folder) is { } listed ? listed.Contains(name) : File.Exists(fullPath);
        }

        private sealed class FolderNames
        {
            private int _asked;
            private bool _unlistable;
            private HashSet<string>? _names;

            // 아직 하나씩 물을 차례이거나 나열할 수 없는 폴더면 null.
            public HashSet<string>? TryList(string folder)
            {
                if (_names is not null || _unlistable || ++_asked <= DirectChecksBeforeListing)
                    return _names;

                try
                {
                    // 숨김·시스템 파일도 File.Exists 는 있다고 한다. 기본값은 그것들을 건너뛰므로 0 으로 둔다.
                    var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var path in System.IO.Directory.EnumerateFiles(folder, "*", options))
                        names.Add(Path.GetFileName(path));

                    return _names = names;
                }
                catch (DirectoryNotFoundException)
                {
                    return _names = [];
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                {
                    // 나열할 권한이 없어도 파일 하나는 열리는 폴더가 있다. 예전처럼 하나씩 묻는다.
                    _unlistable = true;
                    return null;
                }
            }
        }
    }

    // guessed: 적힌 자리에 파일이 없어서 같은 이름을 하위 폴더에서 찾아 붙였는지.
    // 부르는 쪽이 이 결과를 저장 파일에 박지 않도록 구분해서 알려준다.
    private static string ResolveMediaPath(
        string mediaPath, MediaLookup media, out bool guessed, out bool fileExists)
    {
        guessed = false;
        fileExists = false;

        try
        {
            if (Path.IsPathRooted(mediaPath))
            {
                fileExists = File.Exists(mediaPath);
                return mediaPath;
            }

            var directPath = Path.GetFullPath(Path.Combine(media.Directory, mediaPath));
            if (media.Exists(directPath))
            {
                fileExists = true;
                return directPath;
            }

            var fileName = Path.GetFileName(mediaPath);
            if (!string.IsNullOrEmpty(fileName) && media.Index.Value.TryGetValue(fileName, out var indexedPath))
            {
                guessed = true;
                fileExists = true;
                return indexedPath;
            }

            return directPath;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // 잘못된 경로 문자가 섞인 #WAV 줄 하나로 차트 열기 전체가 실패하지 않게 원문을 유지한다.
            return mediaPath;
        }
    }
}
