# muse dash bms editer — 핵심 설계 의도 & Rationale

> `AGENTS.md`에서 2026-12-01에 분리한 원문입니다 (내용 무손실, 상대 링크만 `../../` 기준으로 보정). 허브: [AGENTS.md](../../AGENTS.md)

## 3. 핵심 설계 의도 & Rationale (우회 및 구현 이유)

1. **배포 바이너리 번호 및 아이콘 차별화**:
   - 사용자가 실행 시 헷갈리지 않도록 개인용은 **`1`번 (골드 아이콘, 에셋 100% 내장 단일 exe)**, 릴리즈용은 **`2`번 (블루 아이콘, 에셋 폴더 분리형 exe)**으로 파일명과 아이콘, 창 제목을 완전히 분리했습니다.
2. **원자적 저장 및 인코딩 자동 보존**:
   - Shift_JIS(CP932), CP949, UTF-8(BOM 유무)를 감지하여 원본 인코딩 그대로 저장합니다.
   - 임시 파일(`.tmp`)에 완전히 작성한 후 교체하는 원자적 교체 및 `.bak` 백업 방식을 적용하여 크래시 발생 시 차트 파일 유실을 방지합니다.
3. **타임라인 수식 표준**:
   - 틱(tick) 기반 시간 변환 공식 `time = tick * 240 / bpm`을 [`ChartTimeline.cs`](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs) 한곳에서 통합 관리하여 변속 구간 및 변박 마디에서도 격자와 재생 위치가 1ms 단위로 일치합니다.

4. **타임라인 렌더링 (재생 중 프레임 유지의 핵심)**:
   - 커서·격자 맞춤 번쩍임·드래그 사각형은 [`TimelineControlBase`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) 의 **겹 컨트롤(`OverlayLayer`)** 이 따로 그립니다. 재생 중에 격자·파형을 다시 기록하지 않기 위해서입니다 (`RenderOverlay` 를 재정의).
   - 노트 그리기 루프 안에서는 StyledProperty(`IsHorizontalView`, `DurationSeconds`, `Timeline` 등)를 읽지 않습니다. `NoteGridControl` 은 렌더·클릭 한 번마다 `CaptureAxis()`/`CaptureNoteStyle()` 로 값을 한 번만 읽어 `TimelineAxis`·`NoteStyle` 에 담아 씁니다. `GetValue` 는 노트 수천 개 × 여러 번이면 프레임에 그대로 드러납니다.
   - 격자·파형은 `BeginTimelineRender()` 가 돌려준 구간만 그립니다. 뷰포트를 모르면(비트맵으로 뜰 때, ScrollViewer 밖) 전체를 그려 결과가 달라지지 않습니다.
   - 실측(180초 · 2,688노트 · 헤드리스 Debug): 커서가 화면에 있을 때 프레임 **31~34ms → 약 1.2ms**, 스크롤 약 9.5ms → 약 5.5ms.
5. **재생 경로에서 UI 스레드를 막지 않기**:
   - `KeySoundPlayer.Play` 는 재생 타이머 안에서 불리므로 디스크를 건드리면 안 됩니다. 캐시에 없으면 백그라운드로 넘기고, 없는 파일은 2초 동안 다시 보지 않습니다.
   - OGG 파형 계산과 노트 그림 읽기도 백그라운드입니다. 노트 그림은 준비되는 대로 교체되므로 잠깐 단색으로 보일 수 있습니다(정상).

6. **자동 저장·복구** ([`AutoSaveStore`](../../muse%20dash%20bms%20editer/Services/AutoSaveStore.cs), `MainWindowViewModel.AutoSave.cs`):
   - 사용자 데이터는 전부 `%LocalAppData%\muse dash bms editer\` 아래입니다: `autosave\<세션>\`(60초마다, 최근 5벌), `backups\<차트-해시>\`(저장 전 내용 10세대 + `original.bms`), `settings.json`, `logs\`.
   - **자동 저장 내용은 원본 차트 경로를 기준으로 만듭니다.** `BmsWriter` 가 저장 경로 기준으로 키음 상대 경로를 계산하므로, 자동 저장 폴더를 기준으로 쓰면 복구했을 때 키음이 전부 끊깁니다. 읽을 때도 `BmsParser.Parse(파일, 기준 폴더)` 로 같은 기준을 줍니다.
   - 정상 저장·"저장 안 함"이면 지웁니다. **다음 실행에 남아 있는 것은 곧 비정상 종료의 증거**입니다. 다른 창이 쓰는 폴더는 `session.lock` 으로 가립니다(프로세스가 죽으면 OS 가 풀어 줌).
   - `MainWindow.EnableDesktopServices()` 는 **실제 앱 시작(`App`)에서만** 부릅니다. 헤드리스 창 테스트가 사용자의 설정·자동 저장을 건드리면 안 됩니다. 같은 이유로 `AutoSave` 의 기본값은 null 입니다.

7. **줄바꿈 보존**: 파서가 첫 `\n` 앞의 `\r` 유무로 원본 줄바꿈을 감지해 `BmsChart.NewLine` 에 담고, `BmsWriter` 가 그대로 되돌려 씁니다. 저장만 해도 LF 파일이 CRLF 로 바뀌어 diff 가 전부 달라지는 일을 막습니다.
8. **단일 인스턴스 & 마디 상한**: 탐색기에서 차트를 더블클릭해도 창이 새로 뜨지 않고 이미 떠 있는 창으로 경로가 넘어갑니다(`Program.cs` 의 뮤텍스+파이프). 마디 번호는 `BmsParser.MaxMeasureNumber`(9999) 를 넘으면 노트로 읽지 않고 보존줄로 넘겨, 줄 하나 때문에 파일 전체를 못 여는 일을 막습니다. 단일 인스턴스로 넘어온 경로는 **이미 작업 중인 창**이 받으므로 `OpenChartPathAsync` 로 열어 저장 확인을 거치고, 차트 확장자(.bms/.bme/.bml)가 아니면 무시합니다(실행 직후 인자 열기만 확인 없이 `OpenExternalFileAsync`).
   - 파이프 이름에 **로그인 세션 번호**를 붙입니다. 뮤텍스는 `Local\` 이라 세션마다 따로인데 파이프는 PC 전체 이름이라, 다른 계정이 먼저 띄우면 이쪽 서버가 만들어지지 않고 예외 루프가 CPU 한 코어를 먹었습니다. 오류 시에는 500ms 쉬었다 다시 엽니다.
   - 창이 구독하기 전에 넘어온 경로는 `App.TakePendingExternalOpen()` 에 맡겨 두고, 시작(복구 질문·실행 인자 열기)이 끝나기 전이나 다른 외부 열기 처리 중에 온 경로는 마지막 하나만 미뤄 두었다가 엽니다. 예전에는 버려지거나 복구 질문과 저장 확인 창이 겹쳤습니다.

9. **업데이트 내성 — 끊긴 파일 연결 자동 복구** ([`FileAssociation.RepairIfStale`](../../muse%20dash%20bms%20editer/Services/FileAssociation.cs)):
   - 탐색기 연결은 등록 당시 exe 경로를 그대로 적습니다. 새 버전을 다른 폴더에 풀거나 exe 이름이 바뀌면(v0.1.6 의 `muse dash 1 bms editer N.exe` 개명) 더블클릭이 조용히 실패합니다.
   - 시작할 때(`EnableDesktopServices`, 백그라운드) **등록된 exe 가 디스크에서 사라졌을 때만** 지금 exe 로 다시 적고 `SHCNE_ASSOCCHANGED` 로 탐색기에 알립니다. 등록이 없거나(사용자가 연결을 안 함) 옛 exe 가 남아 있으면(1번·2번 같이 쓰기) **건드리지 않습니다** — 연결은 사용자의 선택입니다. `dotnet.exe`·`testhost` 로 뜬 경우도 제외합니다.
10. **되돌리기 메모리 예산** ([`EditHistory`](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)):
   - 칸마다 노트를 통째 복제하므로 칸 수(100)만으로는 큰 차트(1만 노트↑, 건반 BMS 다운믹스)에서 수십~100MB 가 묶였습니다. 칸들의 노트 수 합을 `MaxTotalNotes`(60만)로 묶고, 그래도 최소 `MinDepth`(10)칸은 남깁니다.
11. **재생 키음 몰아 울림 방지** (`MainWindowViewModel.KeySoundWindow`):
   - 재생 타이머가 늦게 돌면(모달 창·큰 파일 열기로 UI 스레드가 막힘) 그 사이 노트가 한 프레임에 쏟아져 64보이스 상한을 채웠습니다. 최근 0.25초(`MaxKeySoundCatchUpSeconds`)만 울리고, 장치 위치가 뒤로 튀어도 기준(`_lastPlaybackPositionSeconds`)은 앞으로만 갑니다(중복 발음 방지).
12. **저장 분할 수 상한 넘침** ([`BmsWriter.SplitByResolution`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)):
   - 한 마디·레인 노트들의 분모 최소공배수가 1920 을 넘으면 예전에는 1920 으로 잘라 반올림했습니다(7분할 줄 + 1/384 노트 → LCM 2688 → 노트가 저장마다 밀림). 이제 상한 안에 드는 노트끼리 한 줄로 묶고 나머지는 같은 마디·채널의 다음 줄로 씁니다. 보통 차트는 묶음이 하나라 출력이 예전과 같습니다.

13. **장애·버전 오가기 내성 (v0.1.8)**:
   - **설정 앞뒤 호환**: `AppSettings.UnknownFields`(`[JsonExtensionData]`)가 이 버전이 모르는 칸을 그대로 들고 있다가 다시 씁니다. `SchemaVersion` 은 `Math.Max` 로 낮추지 않습니다. 새 설정 칸을 추가할 때 옛 버전 사용자가 지우지 않으니 따로 이주 코드가 필요 없습니다.
   - **키음 디코딩 실패는 캐시하지 않습니다** (`KeySoundPlayer.GetOrLoad`). 실패의 흔한 원인이 "잠깐 잠긴 파일"이라, 영구 기억하면 차트를 다시 열 때까지 소리가 안 납니다. 대신 `_missingUntil` 로 2초 쉬어 재생 중 디스크를 두드리지 않습니다. 캐시에서 뺄 때는 `TryRemove(KeyValuePair)` 로 **같은 Lazy 일 때만** 뺍니다(`ClearCache` 뒤 새 항목 보호).
   - **임시 파일 청소**: `SafeFileWriter.CleanStaleTempFiles` 는 `<차트파일명>.<32자리 hex>.tmp` 형식과 정확히 맞고 1시간 넘은 것만 지웁니다(Windows 와일드카드가 8.3 이름까지 맞추므로 이름을 다시 검사). 설정 임시 파일은 1일.
   - **자동 저장 meta 유실**: 차트가 있으면 `FallbackMeta`(원본 경로 null, `NoteCount = -1` → 복구 창에 "알 수 없음")로 살립니다. 차트·잠금 없는 하루 지난 빈 폴더만 지웁니다.

14. **업데이트·동기화 내성 및 병목 해결 (v0.1.9)**:
   - **ReadOnly 및 파일 잠금(Sharing Violation) 내성**: `SafeFileWriter`, `AppSettings`, `AutoSaveStore`에서 파일 교체 전 대상 파일 및 `.bak`의 `ReadOnly` 속성을 자동 해제하고, 백신(Defender)·클라우드 동기화(OneDrive)의 일시적 파일 잠금에 대비한 3회 지수 백오프 재시도를 탑재했습니다.
   - **타임라인 연산 병목 제거**: `ChartTimeline` 생성 시 변속 위치를 사전 정규화하여 수천 개 노트 렌더링 시 매 호출마다 발생하던 `Math.Clamp`를 제거하고, 경계값 탐색 안전성을 강화했습니다.
   - **그리드 렌더링 최적화**: `NoteGridControl`에서 부동소수점 덧셈 비교 대신 정수 마디 우선 비교로 정렬 성능을 개선하고, 컬렉션 내 추가/삭제 시에도 즉시 갱신되도록 카운트 검증을 보강했습니다.
   - **BMS 헤더 무결성**: `#BMSEDITER_OFFSET`의 `double.IsFinite` 방어 및 `ToDenominator` NaN/음수 방어를 적용했습니다.

15. **키음 믹서 Fast Path 및 대규모 컬렉션·정렬 최적화 (v0.2.0)**:
   - **키음 믹싱 Fast Path**: `KeySoundPlayer.MixOneBuffer`에서 기본 볼륨 100%(`gain == 256`) 시 불필요한 곱셈 및 비트 쉬프트를 생략하고, 음소거(`gain == 0`) 시 샘플 연산을 통째로 건너뛰는 Fast Path를 탑재하여 오디오 스레드 CPU 부하를 대폭 절감했습니다.
   - **뷰모델 정렬 최적화**: `MainWindowViewModel.GetSortedNotes`에서 LINQ `OrderBy`와 부동소수점 덧셈을 제거하고, 정수 마디 우선 `Array.Sort`를 적용하여 대규모 노트 재생 시작 시의 렉을 해소했습니다.
   - **대규모 컬렉션 할당 최적화**: `BulkObservableCollection`에서 `AddRange` 및 `ReplaceAll` 시 사전 용량 확보(`EnsureCapacity`)를 적용하여 수천 개 키음/노트 로드 시 가비지 컬렉션(GC) 발생을 억제했습니다.
   - **BMS 산술 내성 강화**: `BmsWriter`의 최소공배수/최대공약수(`Lcm`/`Gcd`) 계산에서 음수 및 0에 대한 절대값 방어를 보강했습니다.

16. **단일 템포 O(1) Fast Path 및 BMS 식별자 대소문자 내성 (v0.2.1)**:
   - **단일 템포 타임라인 O(1) Fast Path**: `ChartTimeline.SecondsAt` 및 `MeasurePositionAt`에서 변속이나 박자 변경이 없는 일반 차트(`!HasBpmChanges && !HasMeasureLengthChanges`)의 경우 락 획득 및 누적 마디 배열 탐색 없이 단 1회의 곱셈/나눗셈(`pos * 240 / bpm`)으로 즉시 반환하도록 하여 단위 테스트 및 렌더링 속도를 30% 이상 대폭 향상했습니다.
   - **BMS 식별자 대소문자 무결성**: `BmsChart.BpmTable`과 `BmsChart.WavTable`을 `StringComparer.OrdinalIgnoreCase`로 지정하여 `#BPM0A` vs `0a`, `#WAV0A` vs `0a` 등 대소문자 불일치로 인한 키음 및 BPM 참조 누락을 원천 방어했습니다.
   - **BPM 회전자 수치 안정성**: `PreciseBpmDetector.Magnitude`에서 4096스텝 주기 정규화 시 0 나누기 방어(`length > 0`)를 적용했습니다.

17. **다운믹스 파이프라인 및 실전 인게임 차트 연출 규격 (v0.2.2)**:
   - **기계적 1:1 상하 지그재그 억제 & 프레이즈 클러스터링**: 건반 BMS의 좌우 배치를 기계적으로 상하(13/14) 교대로 바꾸면 피로도가 극심해지므로, 마디 및 반마디(2박) 단위 프레이즈 클러스터링을 적용하여 실제 뮤즈대시 특유의 **2연타 및 3연타 손맛(Same-lane run 55~60%)**을 확립했습니다.
   - **복선(톱니바퀴 회피 장애물) 타격 비트 배제**: 건반 음악의 박자 타격 자리에 회피용 장애물(`0502`/`0505`)이 섞이면 판정 피격 및 콤보 단절이 발생하므로, 타격 노트 풀에서 복선을 완전 배제하고 순수 타격 몬스터로만 구성합니다.
   - **삼각형(모션 방향) 마디별 일관성**: 1타마다 Normal ➔ Up(▲) ➔ Down(▼)이 바뀌면 시각적으로 난잡해지므로, 마디/프레이즈 단위로 모션 방향을 고정하여 깔끔한 일관성을 유지합니다.
   - **12~16마디 롱스팬 섹션 테마 지속성**: 2마디마다 몬스터 에셋이 바뀌면 조잡해지므로, 하나의 음악적 악절(벌스, 프리코러스, 코러스 등 12~16마디 이상) 동안 동일한 몬스터 에셋 군단이 지속되도록 보장합니다.
   - **클라이맥스/아웃트로 씬 노트 전환 연출**: 후반부 분위기가 급변하는 마디(예: #115)에서 다른 씬(예: 2번 씬) 몬스터로 전환하여 극적인 시각적 쾌감을 부여합니다.
   - **1:1 원형 커버 규격**: 인게임 디스크 LP UI에 맞춰 `tools/convert_circle_cover.py`를 통해 중앙 크롭 및 안티앨리어싱 원형 마스크(투명 RGBA)를 표준 적용합니다.

18. **전수 감사·병목 해결·안정성/도구/빌드 스크립트 개선 (v0.2.3)**:
   - **Models/Services 연산·오디오 병목 해결**: `KeySoundPlayer` 재사용 `int[]` 믹스 버퍼 + 락 밖 gain/클램핑(다성 클리핑 왜곡 제거) 및 0샘플 무음 WAV 폴백 스팸 차단, `WavDecoder` 44.1kHz PCM16/OGG Fast Path·홀수 샘플 OGG 경계 수정·`FrameCount` 수정, `PreciseBpmDetector` 1x/2x/4x 배각 융합 단일 패스 DFT 및 스칼라 biquad 언롤링, `ChartTimeline` 변속 차트 락프리 `MeasureCacheSnapshot` 조회, `NoteIconImage` 1MB 임시 `colors` 배열 제거 및 핀 고정 `CopyPixels`, `SceneSwap` 커서 기반 O(1) 키 할당 및 `_byUid` 등록 누락 수정, `BmsParser` `#WAV` 최우선 판별·`#IF` 분기 보존·빈 슬롯 무할당, `BmsWriter` 끝점(`0.9999995`) 슬롯 0 텔레포트 방지 및 음악 분모 Fast Path, `WavSearch` 전각 숫자 안전성 + `SplitTokens`.
   - **다운믹스/홀드/도구/빌드 정비**: `KeyboardChartReader` 스타트레일 `Gate` 무대장치 제거·`#WAVCMD` 오탐 차단, `MuseDashKeyResolver` 속도 1~3 인식·단일 정렬, `DownmixEngine` O(1) 홀드 겹침 검사, `HoldPairingEngine`/`HoldRoleClassifier` 대소문자 통일·`UNBEATABLE` 끝 누락 `ParityBreak` 감지·`unbeatable`/`deflate` `downmix` 배치 추가, `tools/*.py` 하드코딩 `H:\` 경로 제거 및 `argparse` CLI 전환·홀드 패리티 덮어쓰기/오프바이원 수정, `build_personal.ps1`/`build_release.ps1` 2회차 삭제 크래시(`-Recurse` 제거) 및 `dotnet clean -c Release` 적용(`--no-incremental` 오류 해소), `win-x64.pubxml` 제거.
   - **ViewModels/Views 렌더/수명주기 안정화**: `TimelineControlBase.EnumerateGridLines` 고BPM 무한 루프 종료 가드, `NoteGridControl` `AffectsMeasure`에서 `NotesProperty` 분리, `WavPaletteWindow` 숨겨진 `WrapPanel` 컨테이너 0개화(`IconItems`/`ListItems`), `VideoPreviewControl` 3중 네비게이션 및 무비디오 JS 할당 제거, `ClearAudio()` 호출 통일 및 다운믹스 시 `CurrentFilePath` 초기화, `OffsetInTime` 0마디 0위치 도달 허용, 키보드/포인터/모달 재진입·`App.EmergencySave` 해제 정리.

19. **2차 심층 감사·키 충돌/O(N²) 병목/메모리 누수 해결 및 패키징 경량화 (v0.2.4)**:
   - **키 충돌·성능 병목·오디오 계약**: 2/3자리 혼용 `#WAV` 키 패딩 정규화(`SceneSwap`, `MuseDashKeyResolver`, `BmsWriter`), `ChartTimeline.EnsureBoundaryLocked` 기하급수적 스냅샷 확장(O(N²) 제거), `BmsParser` 레거시 인코딩 직접 경로 우선 확인 및 `#IF` 내 비-`#` 주석 보존, `Program.cs` `Path.GetFullPath` 정규화, `WavDecoder` 0샘플 무음 더미 식별(`out isValidSilent`) + `KeySoundPlayer` 지연 워커/버퍼 초기화 & `_pendingPlays` generation 추적으로 스레드/메모리 누수 차단, `OggAudioPlayer` 안전 핸들 대입, `NoteIconImporter` `TrySavePng` 읽기전용 해제·예외 격리 및 보스 1회 인코딩, `KeyboardChartReader` `muse_dash` 오탐 제외, `GameProfileCatalog` `null` 리스트 요소 제거.
   - **ViewModels/Views 누수·상태/입력 방어**: `App.ClearEmergencySave` `Equals` 사용(정적 누수 해결), `MainWindow.Files`/`Desktop` 드롭 취소 가드 및 재진입 방지(`_isFileDialogOpen`, `_isConfirmDialogOpen`), 곡 전환 `LoadBms(..., clearAudio: true)` / 다운믹스 선제 `StopPlayback`+`ClearAudio`로 `MeasureCount` 팽창 방지, `VideoPreviewControl` 비동기 init 중 `_isPlaying` 보존, `RemoveWavAsync` 중복 키 유지, `RefreshNoteIcons` 퇴역 카탈로그 스냅샷 해제, `WavPaletteViewModel` 단일 알림 및 `SelectedWavItem` 하이라이트 유지, `TryDetectAudioOffsetMs` ±0.2초 클램프, `PlaceToggle` 빈 레인 우선 확인, `Play()` 곡 끝 재시작(`ResolvePlayStartSeconds`), `Ctrl+휠` `_pendingZoomAnchor` 병합, `OnSelectedWavItemChanged` 히스토리 추적, `OnWindowClosing` `NumberBox` 포커스 커밋.
   - **패키징·리소스 위생**: `.csproj` `<AvaloniaResource Include="Assets\*.ico" />`로 미사용 PNG 3종(~4.53MB) 번들링 제외, `build_release.ps1` `*.png` 일치 복사, `.gitignore` Python 캐시(`__pycache__/`, `*.py[cod]`, `.venv/`) 추가, `tools/*.py` 백업 오염 방지 및 `#WAVCMD`/3자리 BMS 지원.

---


20. **15회 연속 감사 사이클 (v0.2.16 ~ v0.2.30, 2026-12-12)**: 사이클마다 브랜치 `chore/audit-v0.2.X` → 테스트 → main 머지 → 태그·릴리즈.
   - **v0.2.16 정규식 문화권 고정**: 런타임에 만드는 `new Regex(..., IgnoreCase)` 는 *만들 때의 문화권*을 따른다. 터키어(tr-TR) PC 에서는 `I`↔`ı` 규칙 때문에 `0101_AIR.png` 가 `(road|air)` 에 안 걸려 노트 그림 가져오기가 통째로 실패했다(실측). 모든 대소문자 무시 정규식에 `RegexOptions.CultureInvariant` 를 붙였고, `AuditV0216Tests` 가 어셈블리의 모든 정규식을 리플렉션으로 훑어 빠진 것을 잡는다. 소스 생성 정규식(`[GeneratedRegex]`)은 실측상 이미 문화권 영향이 없었지만 같은 규칙으로 맞췄다.
   - **v0.2.17 설정 칸 단위 관용 읽기**: `settings.json` 은 이미 모르는 칸을 `UnknownFields` 로 보존했지만, *아는 칸의 형식*이 하나만 어긋나도(`"VerticalZoom": "abc"`, 다른 버전이 같은 이름에 다른 형식을 적은 경우) `JsonException` 으로 설정 전체가 기본값이 됐다. 이제 문법이 맞으면 `JsonDocument` 로 칸마다 따로 읽어 틀린 칸만 기본값으로 둔다(값 형식 칸의 `null` 도 건너뜀). 1MB 를 넘는 설정 파일은 손상으로 보고 `.corrupt.bak` 로 백업한 뒤 기본값으로 시작한다.
   - **v0.2.18 자동 저장 복구 내성**: 복구 목록은 폴더의 *가장 최근* `.bms` 를 골랐다. 그 판이 0 바이트(디스크 가득 참, 백신이 잘라 냄)면 노트 없는 문서가 복구되고 성한 옛 판은 묻혔다. 이제 비어 있지 않은 가장 최근 판을 고른다. 64KB 를 넘는 `meta.json` 은 깨진 것으로 보고 `FallbackMeta`("제목 없음")로 살린다.
   - **v0.2.19 WAV 열린 data 청크·크기 상한**: 녹음을 끝맺지 못한(스트리밍) WAV 는 data 크기 칸이 `0xFFFFFFFF` 로 남는데, 예전 디코더는 음수 크기에서 `break` 해 소리를 통째로 버렸다(키음이 `PlaySound` 폴백으로만 울림). 이제 파일 끝까지를 data 로 읽는다. 크기 칸이 **0** 인 경우는 정상 무음 더미일 수 있어 건드리지 않는다(뒤에 LIST 청크가 오면 잡음이 된다). data 청크가 512MB(`MaxDataChunkBytes`)를 넘으면 할당 전에 거절한다.
   - **v0.2.20 갈래 안 헤더 원문 보존**: `#IF`·`#CASE` 안의 `#WAV`·`#TITLE`·`#BPM` 은 1단계가 읽어가면서 "에디터가 다시 써 주는 헤더"로 쳐서, 저장하면 블록 밖으로 옮겨지고 같은 번호는 마지막 갈래 것만 남았다. 갈래마다 다른 키음을 쓰는 차트는 열었다 저장만 해도 망가졌다. 이제 갈래 안의 헤더는 원문 자리에 보존하고(`BmsRawLine.Wav`), 화면·재생에는 블록 밖 값 → 없으면 첫 갈래 값을 쓴다. 헤더 읽기는 `BmsParser.Headers.cs` 로 나눴고 갈래 추적(`BranchTracker`)은 1·2단계가 같이 쓴다.
     지운 갈래 키음은 보존줄을 지우지 않고 **저장할 때 건너뛴다**. 보존줄은 되돌리기 스냅샷에 없어서, 지워 버리면 되돌려도 갈래 자리를 잃는다.
   - **v0.2.21 `#WAV` 경로 원문 유지**: 저장할 때 늘 `Path.GetRelativePath` 로 새로 만들어 `sounds/kick.wav` 가 `sounds\kick.wav` 로 바뀌었다. Muse Dash 차트는 모바일(안드로이드)에서도 쓰는데 거기서는 `\` 가 파일 이름의 글자라 키음을 못 찾는다. 적힌 상대 경로가 저장할 자리에서도 같은 파일을 가리키면 원문을 그대로 쓴다. 절대 경로 → 상대 경로, 다른 폴더에 저장할 때의 새 상대 경로는 예전과 같다.
   - **v0.2.22 `#BASE 62` 차트는 열지 않는다**: 62진 번호 차트는 `aa` 와 `AA` 가 다른 키음인데 에디터는 번호를 전부 대문자로 읽는다. 열면 두 키음이 합쳐지고, 저장하면 노트는 대문자·BGM 보존줄은 소문자로 남아 소리가 사라졌다. 여는 자리에서 이유를 알리고 멈춘다(`BmsParser.ThrowIfCaseSensitiveKeys`). 저장할 때 막으면 그때까지의 작업이 날아가므로 여는 자리가 맞다. `#BASE 62` 가 적혀 있어도 소문자 번호를 안 쓰면 36진 차트와 같으니 그대로 연다.
     같은 회차에 건반 BMS 가져오기의 예외 처리도 `LoadBms` 와 같게 넓혔다. 몇 가지 예외만 받아서 50MB 를 넘는 파일을 고르면 알림 대신 처리되지 않은 예외로 빠졌다.
   - **v0.2.23 자리 겹침 검사는 갈래를 본다**: 이동과 마디 복제가 "이미 노트가 있는 자리"를 레인·마디·위치로만 따져서, `#IF 1` 과 `#IF 2` 가 같은 자리를 쓰는 차트에서는 둘을 함께 골라 옮기면 아무 반응이 없고 복제는 한쪽만 됐다. 서로 다른 갈래는 한 판에 같이 나오지 않으니 겹친 것이 아니다. 블록 밖 노트는 어느 갈래와도 같이 나오므로 겹친 것으로 본다(`OccupiedSlots`).
     이동에서는 **옮긴 것끼리 겹치는지 보지 않는다.** 전부 같은 만큼 움직이므로 새로 겹칠 수 없고, 겹쳤다면 파일에서부터 겹쳐 있던 것이다. 같은 채널 줄이 두 번 나오는 차트에서 방향키가 먹지 않던 원인이었다.
   - **v0.2.24 번호 범위 오입력은 막는다**: 검색 창의 번호 범위에 읽을 수 없는 글자가 있으면 그쪽 끝을 열어 뒀다. 한글 입력 상태로 잘못 친 한 글자 때문에 [삭제]·[번호 바꾸기]·[씬 바꾸기]가 고르려던 몇 개가 아니라 차트 전체에 걸렸다. 이제 이유를 알리고 아무것도 하지 않는다. **빈 칸은 "제한 없음"** 이라 잘못이 아니다.
   - **v0.2.25 영상 엔진이 죽으면 스스로 되살린다**: WebView2 는 브라우저·렌더러·GPU 가 따로 도는 프로세스라 그래픽 드라이버 갱신이나 메모리 부족으로 하나씩 죽을 수 있다. 예전에는 브라우저 프로세스가 죽을 때만 다뤘고 그때도 닫기만 해서 영상을 다시 열어야 했다. 이제 렌더러·브라우저가 죽으면 컨트롤러부터 새로 만들고, GPU 가 죽으면 영상만 다시 연다(`GetRecovery`). 재생 중이었으면 지금 커서 자리에서 이어 튼다. 10초 안에 또 죽으면 되풀이하지 않는다. 실제 앱에서 세 프로세스를 차례로 끊어 전부 돌아오는 것을 확인했다(2026-12-12).
     새 컨트롤러는 **이벤트 처리 중에 만들지 않고** `Dispatcher.UIThread.Post` 로 미룬다. WebView2 이벤트 안에서 다시 WebView2 를 부르면 재진입으로 멈춘다.
   - **v0.2.26 음원 끝 뒤의 노트를 알린다**: 음원이 있으면 격자 길이가 곧 곡 길이라, 그 뒤의 노트는 화면에도 미리듣기에도 안 나오면서 파일·통계·검색·삭제에는 남아 있었다. 다른 곡의 음원을 잘못 물려도 차트 뒤쪽이 조용히 잘려 보였다. 상태 표시줄에 몇 개가 몇 마디부터 있는지 적는다(`MainWindowViewModel.AudioEnd.cs`). **격자를 늘려 보여 주는 쪽은 택하지 않았다** — 길이의 기준을 음원에서 떼면 파형·스크럽·스크롤·재생 커서가 전부 같이 바뀌어야 하고, `rhythm bms editer` 는 그렇게 바꾼 뒤 여러 버전에 걸쳐 어긋남을 고쳤다. 실제 커스텀 차트 17개에서는 알림이 뜨지 않는 것을 확인했다.
     같은 날 그 17개를 열고 저장해 원본과 견줬다: `#` 줄이 하나도 빠지거나 바뀌지 않았다(v0.2.20~21 의 저장 변경 확인).
   - **v0.2.27 차트 열기의 파일 확인 묶기**: 키음마다 `File.Exists` 를 불러서, 씬 폴더 35개에 키음 1,728개를 적은 실제 차트는 열기(파싱) 시간의 3분의 2가 이 확인이었다. 같은 폴더를 네 번째 물을 때부터 폴더 목록을 한 번 읽어 거기서 찾는다(`MediaLookup`). 실측(실제 커스텀 차트, `DOTNET_TieredCompilation=0`, 60회 중 최솟값): 파싱 11.8ms → 7.4ms, 디스크 왕복 1,728번 → 약 140번. SSD 에서는 체감하기 어려운 차이지만 HDD·네트워크 드라이브에서는 왕복 수가 곧 멈춤 시간이다. 처음 세 번을 하나씩 묻는 것은 키음 몇 개짜리 차트를 파일 수만 개짜리 폴더에서 열 때 폴더 전체를 나열하지 않으려는 것이다.
     목록을 읽을 때 `AttributesToSkip = 0` 을 꼭 둔다. 기본값은 숨김·시스템 파일을 건너뛰는데 `File.Exists` 는 그것도 있다고 하므로 답이 달라진다. 8.3 짧은 이름(`~` 포함)은 목록에 없어서 예전처럼 직접 묻는다.
   - **v0.2.28 업데이트 내성 장치**: 이 저장소에는 CI 가 없다(2026-12-05 에 채택하지 않기로 함). 그래서 약속이 어긋나도 릴리즈 뒤에야 보였다. 루트 `global.json` 으로 .NET 10 SDK 대역을 고정하고, `.gitattributes` 로 저장소 줄바꿈을 LF 로 못 박고, `RepositoryConsistencyTests` 가 릴리즈 전 테스트에서 버전 표기(csproj·README·AGENTS·known_issues)·SDK 와 대상 프레임워크·Avalonia 패키지 버전·배포 프로필(2번에 게임 그림 금지, exe 이름 고정)·문서 상대 링크를 확인한다.
   - **v0.2.29 오디오 장치가 멈추면 스스로 풀려난다**: 재생 중 장치가 응답을 멈추면(절전 복귀·헤드셋 분리·드라이버 재시작) waveOut 은 오류를 돌려주지 않고 버퍼 완료 신호만 안 준다. 키음 믹서는 그 신호를 끝없이 기다려서 앱을 다시 켤 때까지 키음이 안 났고, 배경음은 커서가 선 채 재생 중 상태가 풀리지 않았다. 이제 진행이 멈춘 시간을 재서(`StallDetector`) 키음은 1초 만에 장치를 닫고 다음 소리에서 다시 열고, 배경음은 3초 만에 재생을 멈추고 알린다. 문턱이 다른 이유: 키음 버퍼는 다 합쳐 70ms 라 1초면 확실하지만, 배경음은 블루투스 장치를 깨우는 동안에도 위치가 0 에 머문다.
     검증은 실제 출력 장치를 `waveOutPause` 로 세워서 했다(신호가 안 오고 위치가 얼어붙는 증상이 같다). 고치기 전 코드에서 같은 테스트가 실패하는 것을 먼저 확인했다. **장치를 실제로 뽑아 보지는 않았다.**
   - **v0.2.30 무작위 왕복 시험과 거기서 나온 저장 문제 셋**: 사람이 떠올린 경우만 테스트해서는 조건이 겹친 자리를 놓친다. `ChartFuzzTests` 가 씨앗이 정해진 무작위 차트 600개(중첩 `#RANDOM`·`#SWITCH`, 3자리 번호, 깨진 줄)를 열고 저장하고 다시 열어 노트·키음·마디 길이·변속·보존줄이 같은지, 두 번째 저장이 첫 번째와 글자까지 같은지 본다. 30만 개까지 돌려 확인했고, 찾은 것은 셋이다. ① 키음이 전부 3자리인 차트에서 정의되지 않은 번호만 있는 줄이 2자리로 잘려 자리와 번호가 바뀜 ② 마디가 거꾸로 적힌 파일에서 `#IF` 덩어리가 `#RANDOM` 보다 먼저 저장됨 ③ 갈래 안팎에 같은 마디의 길이(02)가 있으면 저장하면서 앞뒤가 바뀌어 다른 값이 이김.
     갈래 번호(`BranchId`)는 왕복에서 달라질 수 있어 비교하지 않는다. 블록이 첫 줄의 마디 자리로 옮겨 가기 때문이다. 대신 "한 갈래에 같이 있던 것들"이 그대로 한 갈래인지를 본다.
   - **구간 반복(A-B) — 2026-12-16, 버전 미표기**: `rhythm bms editer` 에 먼저 넣은 것을 옮겨 왔다(`MainWindowViewModel.Loop.cs`, `TimelineControlBase.LoopRegion.cs`). 구간은 **마디 위치**로 든다. 초로 들면 BPM·오프셋을 바꿀 때 다른 마디를 가리킨다. 커서 → 마디는 `음원 시각 + 오프셋`(커서가 그려지는 자리, 붙여넣기와 같은 식)이다.
     되돌리기는 `UpdatePlaybackPosition` 이 커서를 B 너머로 옮기기 전에 B 바로 앞까지의 키음을 울리고 `PlayFrom(A)` 를 부른다. 이 편집기는 키음을 예약하지 않고 틱마다 그 구간의 노트를 바로 울리므로(`PlayNotesInTimeRange`) rhythm bms editer 처럼 B 뒤 키음 예약을 막을 일이 없고, 재생 시작에 lead-in 무음도 없어 되돌아갈 때 틈이 거의 없다. 재생은 음원 끝에서 멈추므로 구간 끝은 `OggDurationSeconds` 에서 자른다.
     테스트를 위해 파일 없이 무음 음원을 붙이는 `UseAudioForTest` 와 타이머 한 틱을 돌리는 `RefreshPlaybackPosition`(둘 다 internal)을 뒀다. 실제 앱 확인(2026-12-16)은 SendKeys 대신 **창 핸들에 PostMessage** 로 키를 보냈다. SendKeys 는 앞에 다른 창이 떠 있으면 그 창으로 키가 간다.
