using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using bms_editer.Services;
using bms_editer.ViewModels;
using bms_editer.Views;

namespace bms_editer;

// 실제로 앱을 띄울 때만 켜는 것들: 설정 · 최근 파일 · 자동 저장 복구 · 끌어다 놓기 · 외부 변경 감지.
//
// 생성자에 넣지 않은 이유: 헤드리스 창 테스트도 MainWindow 를 만든다.
// 테스트가 사용자의 설정·자동 저장 폴더를 건드리면 안 된다.
public partial class MainWindow
{
    private AppSettings? _settings;
    private bool _isCheckingExternalChange;

    public void EnableDesktopServices()
    {
        if (DataContext is not MainWindowViewModel vm)
            return;

        _settings = AppSettings.Load();
        vm.ApplySettings(_settings);
        vm.AutoSave = new AutoSaveStore();
        vm.StartAutoSaveTimer();

        RestoreWindowPlacement(_settings);
        RebuildRecentFilesMenu();

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnWindowDragOver);
        AddHandler(DragDrop.DropEvent, OnWindowDrop);

        Activated += OnWindowActivated;
        App.ExternalOpenRequested += OnExternalOpenRequested;
        Closed += OnDesktopServicesClosed;

        RepairFileAssociationInBackground();
    }

    private void OnDesktopServicesClosed(object? sender, EventArgs e)
    {
        Activated -= OnWindowActivated;
        App.ExternalOpenRequested -= OnExternalOpenRequested;
        RemoveHandler(DragDrop.DragOverEvent, OnWindowDragOver);
        RemoveHandler(DragDrop.DropEvent, OnWindowDrop);
        Closed -= OnDesktopServicesClosed;
    }

    // 업데이트로 exe 경로가 바뀌어 끊긴 탐색기 연결을 조용히 되살린다(FileAssociation.RepairIfStale).
    // 레지스트리 접근이 느린 PC 도 있어 창 띄우기를 막지 않게 뒤로 넘긴다. 실패해도 앱 쓰기와는 무관하다.
    private static void RepairFileAssociationInBackground()
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } exePath)
            return;

        _ = Task.Run(() =>
        {
            try
            {
                if (OperatingSystem.IsWindows() && FileAssociation.RepairIfStale(exePath))
                    ShellNotify.AssociationsChanged();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"파일 연결 복구 실패: {ex.Message}");
            }
        });
    }

    // 시작(자동 저장 복구 질문·실행 인자 열기)이 끝나기 전이거나 다른 외부 열기를 처리하는 중에
    // 들어온 경로. 그 사이에 바로 열면 복구 질문 창과 저장 확인 창이 겹쳐 뜨고, 복구한 내용을
    // 확인 없이 덮어쓸 수 있다. 마지막 하나만 맡아 두었다가 앞의 일이 끝나면 연다.
    private bool _startupCompleted;
    private bool _isHandlingExternalOpen;
    private string? _deferredExternalOpen;

    private void OnExternalOpenRequested(string? filePath)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                if (_isClosed)
                    return;

                if (WindowState == WindowState.Minimized)
                    WindowState = WindowState.Normal;

                Activate();

                if (!IsChartPath(filePath))
                    return;

                if (!_startupCompleted || _isHandlingExternalOpen)
                {
                    _deferredExternalOpen = filePath;
                    return;
                }

                await HandleExternalOpenAsync(filePath!);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"외부 파일 열기 처리 실패: {ex.Message}");
            }
        });
    }

    private static bool IsChartPath(string? filePath)
        => !string.IsNullOrWhiteSpace(filePath)
           && FolderMedia.ChartExtensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);

    private async Task HandleExternalOpenAsync(string filePath)
    {
        _isHandlingExternalOpen = true;
        try
        {
            var next = filePath;
            while (next is not null)
            {
                // 이미 작업 중인 창이므로 저장 안 한 내용이 있으면 확인을 받는다(실행 직후 인자 열기와 다르다).
                if (DataContext is MainWindowViewModel vm)
                    await OpenChartPathAsync(vm, next);

                next = _deferredExternalOpen;
                _deferredExternalOpen = null;
            }
        }
        finally
        {
            _isHandlingExternalOpen = false;
        }
    }

    // 창이 뜬 직후 한 번. 복구를 먼저 묻고, 복구하지 않았을 때만 실행 인자의 파일을 연다.
    public async Task RunStartupAsync(string? startupPath)
    {
        try
        {
            var recovered = await OfferAutoSaveRecoveryAsync();

            if (!recovered && startupPath is not null)
                await OpenExternalFileAsync(startupPath);
        }
        finally
        {
            _startupCompleted = true;
        }

        // 시작하는 동안 두 번째 실행이 넘긴 경로가 있으면 이제 연다.
        var appPending = App.TakePendingExternalOpen();
        var pending = _deferredExternalOpen ?? appPending;
        _deferredExternalOpen = null;
        if (IsChartPath(pending))
            await HandleExternalOpenAsync(pending!);
    }

    private async Task<bool> OfferAutoSaveRecoveryAsync()
    {
        if (DataContext is not MainWindowViewModel { AutoSave: { } store } vm)
            return false;

        foreach (var entry in store.FindRecoverable())
        {
            var name = entry.Meta.OriginalPath ?? "제목 없음 (저장한 적 없는 문서)";
            var when = entry.Meta.SavedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

            var choice = await ConfirmWindow.ShowThreeWayAsync(
                this,
                "지난번에 앱이 정상적으로 닫히지 않아 저장되지 않은 작업이 남아 있습니다.\n\n"
                + $"파일: {name}\n자동 저장 시각: {when}\n노트 수: {(entry.Meta.NoteCount < 0 ? "알 수 없음" : entry.Meta.NoteCount.ToString())}\n\n"
                + "복구해도 원본 파일은 저장하기 전까지 바뀌지 않습니다. 취소하면 다음 실행 때 다시 묻습니다.",
                confirmText: "복구",
                alternateText: "버리기",
                title: "작업 복구");

            if (choice == ConfirmChoice.Cancel)
                return false;

            if (choice == ConfirmChoice.Alternate)
            {
                store.Delete(entry);
                continue;
            }

            if (!vm.RecoverAutoSave(entry))
            {
                await ConfirmWindow.ShowMessageAsync(this, $"복구하지 못했습니다.\n\n{vm.LastErrorMessage}", "작업 복구");
                return false;
            }

            if (entry.Meta.OriginalPath is { } original && Path.GetDirectoryName(original) is { } folder && Directory.Exists(folder))
                await LoadFolderAudioAndVideoAsync(vm, folder);

            return true;
        }

        return false;
    }

    private void RestoreWindowPlacement(AppSettings settings)
    {
        if (settings.WindowWidth is > 200 and { } width)
            Width = width;

        if (settings.WindowHeight is > 200 and { } height)
            Height = height;

        // 모니터를 뺐거나 Windows DWM 보이지 않는 테두리(-7px) 때문에 좌상단 1점만 보면 복원이 실패한다.
        // 타이틀바 영역과 겹치는 모니터를 찾아 WorkingArea 안으로 안전하게 당겨 복원한다.
        if (settings.WindowX is { } x && settings.WindowY is { } y)
        {
            var probeWidth = (int)Math.Max(200, Width);
            var screen = Screens.ScreenFromBounds(new PixelRect(x, y, probeWidth, 40))
                ?? Screens.ScreenFromPoint(new PixelPoint(x + 20, y + 20));
            if (screen is not null)
            {
                var work = screen.WorkingArea;
                var clampedX = Math.Clamp(x, work.X - 16, Math.Max(work.X, work.Right - 120));
                var clampedY = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Bottom - 80));
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(clampedX, clampedY);
            }
        }

        if (settings.IsWindowMaximized)
            WindowState = WindowState.Maximized;
    }

    // Closing 때마다 적어 둔다. Closed 뒤에는 창 크기를 믿을 수 없다.
    private void CaptureWindowPlacement()
    {
        if (_settings is null)
            return;

        _settings.IsWindowMaximized = WindowState == WindowState.Maximized;

        // 최대화·최소화 중의 크기를 적으면 다음에 복원 크기가 사라진다.
        if (WindowState != WindowState.Normal)
            return;

        _settings.WindowWidth = ClientSize.Width;
        _settings.WindowHeight = ClientSize.Height;
        _settings.WindowX = Position.X;
        _settings.WindowY = Position.Y;
    }

    private void SaveSettingsIfEnabled()
    {
        if (_settings is null || DataContext is not MainWindowViewModel vm)
            return;

        vm.CaptureSettings(_settings);
        _settings.Save();
    }

    private void RememberRecentFile(string path)
    {
        if (_settings is null)
            return;

        _settings.AddRecentFile(path);
        _settings.Save();
        RebuildRecentFilesMenu();
    }

    private void RebuildRecentFilesMenu()
    {
        RecentFilesMenu.Items.Clear();

        var recent = _settings?.RecentFiles ?? new();
        RecentFilesMenu.IsEnabled = recent.Count > 0;

        foreach (var path in recent)
        {
            // Header 를 글자 그대로 주면 파일 이름의 '_' 가 단축키 표시로 읽혀 사라진다.
            var item = new MenuItem { Header = new TextBlock { Text = path } };
            item.Click += async (_, _) =>
            {
                try
                {
                    if (DataContext is MainWindowViewModel vm)
                        await OpenChartPathAsync(vm, path);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[RecentFilesMenu] {ex}");
                }
            };

            RecentFilesMenu.Items.Add(item);
        }
    }

    private void OnWindowDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private bool _isHandlingDrop;

    // .bms → 열기 · 폴더 → 폴더 열기 · .ogg → 음원 · .mp4/.webm 등 → 영상 · .wav → 키음 추가.
    // 여러 종류를 한꺼번에 끌어다 놓아도(예: .bms + .ogg + .mp4) 빠짐없이 차례로 연다.
    private async void OnWindowDrop(object? sender, DragEventArgs e)
    {
        if (_isClosed || _isHandlingDrop || DataContext is not MainWindowViewModel vm)
            return;

        var paths = e.DataTransfer.TryGetFiles()?
            .Select(item => item.TryGetLocalPath())
            .Where(path => path is not null)
            .Select(path => path!)
            .ToArray();

        if (paths is not { Length: > 0 })
            return;

        e.Handled = true;
        _isHandlingDrop = true;
        try
        {
            var folder = paths.FirstOrDefault(Directory.Exists);
            if (folder is not null)
            {
                if (await vm.ConfirmDiscardIfNeededAsync("현재 작업 중인 내용이 모두 사라집니다.\n폴더를 열까요?"))
                    await LoadFolderMediaAsync(vm, folder);

                return;
            }

            var chartPath = paths.FirstOrDefault(p => FolderMedia.ChartExtensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase));
            var oggPath = paths.FirstOrDefault(p => string.Equals(Path.GetExtension(p), ".ogg", StringComparison.OrdinalIgnoreCase));
            var videoPath = paths.FirstOrDefault(p => FolderMedia.VideoExtensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase));
            var wavPaths = paths
                .Where(p => string.Equals(Path.GetExtension(p), ".wav", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (chartPath is not null
                && !await OpenChartPathAsync(vm, chartPath, loadFolderAudio: oggPath is null, loadFolderVideo: videoPath is null))
            {
                return;
            }

            var document = vm.DocumentGeneration;
            if (oggPath is not null)
            {
                if (await vm.LoadOggAsync(oggPath) == OggLoadResult.Failed)
                    await ConfirmWindow.ShowMessageAsync(this, $"OGG를 불러오지 못했습니다.\n\n{vm.LastErrorMessage}", "OGG 로드 실패");
            }

            // 음원을 읽는 사이 다른 문서를 열었으면, 같이 놓은 영상·키음을 그 문서에 붙이지 않는다.
            if (_isClosed || document != vm.DocumentGeneration)
                return;

            if (videoPath is not null)
                vm.LoadVideo(videoPath);

            if (wavPaths.Length > 0)
            {
                vm.AddWavs(wavPaths);
                if (vm.LastErrorMessage is not null)
                    await ConfirmWindow.ShowMessageAsync(this, $"키음을 추가하지 못했습니다.\n\n{vm.LastErrorMessage}", "키음 추가 실패");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[OnWindowDrop] {ex}");
        }
        finally
        {
            _isHandlingDrop = false;
        }
    }

    // 다른 프로그램에서 돌아왔을 때 차트나 OGG 음원이 밖에서 바뀌었으면 알린다.
    private async void OnWindowActivated(object? sender, EventArgs e)
    {
        if (_isClosed || !_startupCompleted || _isClosingDialogOpen || _isFileDialogOpen || _isCheckingExternalChange
            || DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        var bmsChanged = vm.ShouldNotifyExternalChange();
        var oggChanged = vm.ShouldNotifyExternalOggChange();
        if (!bmsChanged && !oggChanged)
            return;

        _isCheckingExternalChange = true;
        try
        {
            if (bmsChanged && vm.CurrentFilePath is { } bmsPath)
            {
                var name = Path.GetFileName(bmsPath);
                var warning = vm.IsDirty ? "\n\n다시 열면 에디터에서 고친 내용은 사라집니다." : "";

                if (await ConfirmWindow.ShowAsync(this, $"'{name}' 이(가) 다른 프로그램에서 바뀌었습니다.\n다시 열까요?{warning}", "파일이 바뀜")
                    && !vm.LoadBms(bmsPath))
                {
                    await ConfirmWindow.ShowMessageAsync(this, $"다시 열지 못했습니다.\n\n{vm.LastErrorMessage}", "열기 실패");
                }
            }

            if (oggChanged && vm.OggFilePath is { } oggPath)
            {
                var oggName = Path.GetFileName(oggPath);
                if (await ConfirmWindow.ShowAsync(
                    this,
                    $"'{oggName}' 음원이 다른 프로그램에서 바뀌었습니다.\n다시 불러올까요?\n\n파형과 자동 BPM 분석이 새 음원으로 갱신됩니다.",
                    "음원이 바뀜")
                    && await vm.ReloadOggAsync(preserveCursor: true) == OggLoadResult.Failed)
                {
                    await ConfirmWindow.ShowMessageAsync(this, $"OGG를 다시 불러오지 못했습니다.\n\n{vm.LastErrorMessage}", "OGG 재로드 실패");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[OnWindowActivated] {ex}");
        }
        finally
        {
            _isCheckingExternalChange = false;
        }
    }

    // 저장 직전 확인. 계속 저장해도 되면 true.
    private async Task<bool> EnsureMayOverwriteAsync(MainWindowViewModel vm, string path)
    {
        if (!string.Equals(path, vm.CurrentFilePath, StringComparison.OrdinalIgnoreCase) || !vm.HasExternalChange())
            return true;

        var choice = await ConfirmWindow.ShowThreeWayAsync(
            this,
            $"'{Path.GetFileName(path)}' 이(가) 이 파일을 연 뒤에 다른 프로그램에서 바뀌었습니다.\n\n"
            + "덮어쓰면 밖에서 고친 내용이 사라지고, 다시 열면 에디터에서 고친 내용이 사라집니다.",
            confirmText: "덮어쓰기",
            alternateText: "다시 열기",
            title: "파일이 바뀜");

        if (choice == ConfirmChoice.Confirm)
            return true;

        if (choice == ConfirmChoice.Alternate && !vm.LoadBms(path))
            await ConfirmWindow.ShowMessageAsync(this, $"다시 열지 못했습니다.\n\n{vm.LastErrorMessage}", "열기 실패");

        return false;
    }

    private async void OnImportKeysoundsClick(object? sender, RoutedEventArgs e)
    {
        if (_isClosed || _isFileDialogOpen || DataContext is not MainWindowViewModel vm)
            return;

        _isFileDialogOpen = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "키음 표를 가져올 뮤즈 대시 차트 선택",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("BMS 차트 파일") { Patterns = new[] { "*.bms", "*.bme", "*.bml" } },
                },
            });

            var path = files.FirstOrDefault()?.TryGetLocalPath();
            if (path is null || _isClosed)
                return;

            // 표를 통째로 갈아끼우므로 같은 번호의 노트가 다른 소리를 가리키게 될 수 있다.
            if (vm.Chart.Notes.Count > 0
                && !await ConfirmWindow.ShowAsync(this, "지금 키음 표를 통째로 바꿉니다. 노트의 소리가 달라질 수 있습니다.\n되돌리기(Ctrl+Z)로 되돌릴 수 있습니다.\n\n계속할까요?", "키음 표 가져오기"))
            {
                return;
            }

            if (_isClosed)
                return;

            var count = vm.ImportKeysoundsFrom(path);
            await ConfirmWindow.ShowMessageAsync(
                this,
                count < 0
                    ? vm.LastErrorMessage ?? "가져오지 못했습니다."
                    : $"키음 {count}개를 가져왔습니다.\n다른 폴더에 저장한다면 씬 WAV 폴더도 같이 복사해 주십시오.",
                "키음 표 가져오기");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[OnImportKeysoundsClick] {ex}");
        }
        finally
        {
            _isFileDialogOpen = false;
        }
    }

    private (double Ratio, double InView)? _pendingZoomAnchor;

    // Ctrl+휠: 마우스가 가리키는 자리를 그대로 둔 채 세로 줌을 바꾼다.
    private void OnEditorWheelTunnel(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || DataContext is not MainWindowViewModel vm)
            return;

        if (_pendingZoomAnchor is null)
        {
            var pointer = e.GetPosition(EditorSurface);
            var offset = EditorScrollViewer.Offset;
            var along = vm.IsHorizontalView ? pointer.X : pointer.Y;
            var inView = along - (vm.IsHorizontalView ? offset.X : offset.Y);
            var ratio = along / Math.Max(1.0, GetTimelineLength(vm));
            _pendingZoomAnchor = (ratio, inView);

            // 새 길이는 레이아웃이 끝나야 스크롤에 반영된다. 빠른 연속 휠은 최초 기준점을 유지해 한 번에 맞춘다.
            Dispatcher.UIThread.Post(() =>
            {
                if (_pendingZoomAnchor is not { } anchor)
                    return;
                _pendingZoomAnchor = null;

                var target = (anchor.Ratio * GetTimelineLength(vm)) - anchor.InView;
                EditorScrollViewer.Offset = vm.IsHorizontalView
                    ? new Vector(Math.Max(0, target), EditorScrollViewer.Offset.Y)
                    : new Vector(EditorScrollViewer.Offset.X, Math.Max(0, target));
            }, DispatcherPriority.Background);
        }

        vm.VerticalZoom = Math.Clamp(
            vm.VerticalZoom * Math.Pow(1.15, e.Delta.Y),
            MainWindowViewModel.MinVerticalZoom,
            MainWindowViewModel.MaxVerticalZoom);

        e.Handled = true;
    }
}
