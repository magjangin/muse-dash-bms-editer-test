[한국어](code_explanation.md) · [English](../../docs-en/architecture/code_explanation.md) · [日本語](../../docs-ja/architecture/code_explanation.md) · [简体中文](../../docs-zh-CN/architecture/code_explanation.md)

# 코드 설명서 (Code Explanation)

이 문서는 에디터를 이루는 소스 파일 하나하나의 역할과, 파일들 사이로 데이터가 어떻게 흐르는지를 설명합니다.
파일을 새로 만들거나 없애면 이 표도 같이 고쳐 주십시오.

---

## 🧭 0. 한눈에 보는 흐름

```
열기      BmsParser ──> BmsChart (노트 · 보존줄 · 키음 표 · BPM 변화 · 마디 길이)
                          │
                          ▼
편집      격자 클릭 · 검색 창 · 컨트롤 패널 ──> MainWindowViewModel 의 편집 메서드
                          │
                          ▼  모든 편집이 NotifyNotesChanged 한 곳을 지난다
          ├─ EditHistory        되돌리기 칸 기록 (문서 통째 스냅샷)
          ├─ HoldPairingEngine  홀드 · 샌드백 짝 다시 읽기 (muse_dash 프로파일)
          └─ 화면 갱신            격자 · 통계 · 컨트롤 패널

그리기    ChartTimeline (마디 위치 <-> 초) ──> NoteGridControl · OggWaveformControl

저장      BmsWriter ──> SafeFileWriter (원본 인코딩 유지 · 임시 파일 후 교체 · .bak)

가져오기  KeyboardChartReader ──> LanePlanner ──> DownmixEngine ──> 문서 통째 교체 (되돌리기 한 칸)
```

---

## 📂 1. Models (데이터 모델)

| 파일명 | 역할 및 핵심 구조 |
| :--- | :--- |
| **[BmsChart.cs](../../muse%20dash%20bms%20editer/Models/BmsChart.cs)** | 문서 전체의 컨테이너입니다. 헤더(`Header`), 노트(`Notes`), 키음 표(`WavTable`), 확장 BPM 표(`BpmTable`), 마디 길이 배율(`MeasureLengths`), BPM 변화(`BpmChanges`), 편집하지 않는 원문 줄(`PreservedLines`), 조건 블록이 있었는지(`HasConditionalBlocks`)를 들고 있습니다. 컬렉션을 옮기는 자리는 `ReplaceContentWith` / `Clear` 한 곳뿐입니다. |
| **[BmsHeader.cs](../../muse%20dash%20bms%20editer/Models/BmsHeader.cs)** | 제목 · 아티스트 · 장르 · 기본 BPM · `#PLAYER`(파일 값 1/2/3) · `#RANK` · 레벨 · 음원 오프셋(`AudioOffsetMs`, 에디터 전용 `#BMSEDITER_OFFSET`)입니다. 확장 헤더는 여기 담지 않고 보존줄로 둡니다. |
| **[BmsNote.cs](../../muse%20dash%20bms%20editer/Models/BmsNote.cs)** | 노트 한 개입니다. 마디(`Measure`), 레인(`LaneId`), 마디 안 위치(`Position`, 0.0~1.0), 키음 번호(`WavKey`), 조건 갈래(`BranchId`, 0이면 조건 밖), 원문 줄 번호(`SourceLineOrder`)를 가집니다. 파서는 `Type` 을 언제나 `Normal` 로 둡니다 — 홀드는 노트를 고쳐 만드는 것이 아니라 짝 검사가 얹는 파생 정보입니다. 격자·검색이 주고받는 인자(`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`, `NoteMoveDirection`, `NoteSelectionSource`)도 여기 있습니다. |
| **[BpmChange.cs](../../muse%20dash%20bms%20editer/Models/BpmChange.cs)** | 곡 도중 BPM 변화 한 건(마디, 마디 안 위치, 새 BPM)입니다. `#xxx03` 과 `#xxx08` 어느 쪽에서 왔든 같은 모양으로 다룹니다. |
| **[BmsRawLine.cs](../../muse%20dash%20bms%20editer/Models/BmsRawLine.cs)** | 에디터가 해석하지 않고 그대로 되돌려 쓰는 원문 줄(BGM, BPM 변화, 2P 채널, 확장 헤더, 주석, 조건 제어 줄 등)입니다. 원래 줄 순서(`Order`)와 조건 갈래(`BranchId`), 제어 줄 여부(`IsControlFlow`)를 추적합니다. |
| **[BmsWavItem.cs](../../muse%20dash%20bms%20editer/Models/BmsWavItem.cs)** | 키음 목록 한 줄입니다. 재생용 실제 경로(`FilePath`), 파일에 적혀 있던 글자(`SourceText`), 하위 폴더에서 같은 이름을 찾아 붙였는지(`IsPathGuessed`)를 나눠 들고 있어, 추측한 경로를 저장 파일에 박지 않습니다. |
| **[LaneDefinition.cs](../../muse%20dash%20bms%20editer/Models/LaneDefinition.cs)** | 격자에 띄울 레인 목록입니다. 기본값은 `16 · 11 · 12 · 13 · 14 · 15 · 18` 입니다. 뮤즈 대시가 읽는 채널은 `13 · 14 · 15 · 18` 뿐이고, 나머지는 건반 에디터 시절 레인이 남아 있는 것입니다. |
| **[GameProfile.cs](../../muse%20dash%20bms%20editer/Models/GameProfile.cs)** | 게임 하나의 규칙입니다. 홀드 짝 규칙(`HoldRule` — 종류, 채널, 시작/끝을 가리는 방법 `HoldRoleRule`, 짝 방식 `HoldPairingPolicy`, 범위 `HoldScope`), UID 로 종류를 정하는 표(`UidTable`), 다운믹스용 화면 배치(`DownmixLayout`), 규칙의 확인 수준(`ProfileVerification`)을 담습니다. 값은 `Profiles/*.json` 에서 읽습니다. |
| **[HoldModels.cs](../../muse%20dash%20bms%20editer/Models/HoldModels.cs)** | 짝 검사 결과입니다. 짝 하나(`HoldLink` — 머리·꼬리 노트를 가리키기만 함), 진단 한 줄(`HoldDiagnostic` — 고아 시작/끝, 순서 뒤집힘 등), 둘을 묶은 `HoldPairingResult` 입니다. |
| **[WavSearch.cs](../../muse%20dash%20bms%20editer/Models/WavSearch.cs)** | 키음 파일명 정리(`CleanName`, `DisplayName`), 씬 라벨(`SceneLabel`), 특성 추출(`Traits`), 공백 구분·초성 검색 매칭(`Matches`) 헬퍼입니다. |

---

## ⚙️ 2. Services (엔진)

### 2-1. 파일 읽기 · 쓰기

| 파일명 | 역할 및 핵심 기술 |
| :--- | :--- |
| **[BmsParser.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.cs)** | BMS 파일을 `BmsChart` 로 읽습니다. 바이트로 한 번만 읽고 BOM → UTF-8(엄격) → CP932/CP949 순으로 인코딩을 가립니다(`#WAV` 파일명이 폴더에 실제로 있는지가 1순위 증거). 2자리/3자리 키음 배치를 가리고, 편집 레인이 아닌 줄은 원문 보존줄로 남기면서 `#xxx02`·`#xxx03`·`#xxx08` 은 시간축용으로 따로 읽습니다. 조건 제어 줄은 `BranchTracker` 가 따라가며 줄마다 갈래 번호를 붙입니다(`#IF`~`#ENDIF`, `#SWITCH` 안에서는 `#CASE` 마다 앞 갈래를 닫고 새 갈래). 다운믹서가 같은 인코딩 판별을 쓰도록 `ReadLinesForAnalysis` 를 엽니다. |
| **[BmsParser.Data.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Data.cs)** | `Parse()` 의 2단계입니다. 데이터 줄을 노트·시간축 값·보존 줄로 푸는 `DataReader` 가 있습니다. 2자리/3자리 키 폭도 여기서 가립니다. |
| **[BmsParser.ControlFlow.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.ControlFlow.cs)** | `BmsParser` 에서 분리한 조건 제어문(`BranchTracker`) 추적기입니다. `#IF`~`#ENDIF`·`#SWITCH`/`#CASE`/`#DEF`/`#ENDSW` 의 갈래 번호를 1·2단계가 같이 씁니다. |
| **[BmsParser.Encoding.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Encoding.cs)** | `BmsParser` 에서 분리한 인코딩 감지(BOM → 엄격 UTF-8 → CP932/CP949)와 줄바꿈 감지·`ReadLinesForAnalysis` 입니다. |
| **[BmsParser.Headers.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Headers.cs)** | 1단계 헤더 읽기(`HeaderReader`). 조건 블록 갈래 안의 헤더는 원문을 그 자리에 보존하고(`BmsRawLine.Wav`), 화면·재생에는 블록 밖 값 → 없으면 첫 갈래 값을 씁니다(v0.2.20). |
| **[BmsParser.MediaPaths.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.MediaPaths.cs)** | 키음 경로 풀기. 차트 하나를 여는 동안 쓰는 파일 확인 창구(`MediaLookup`)가 폴더 목록을 한 번만 읽어 `File.Exists` 왕복을 줄이고(v0.2.27), 적힌 자리에 없으면 하위 폴더 이름 색인에서 찾습니다. |
| **[BmsWriter.cs](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)** | 문서를 BMS 텍스트로 씁니다. 값이 빈 헤더는 쓰지 않고, 보존한 헤더와 `#WAV`(중복 번호는 마지막 것 하나)를 쓴 뒤 데이터 줄을 씁니다. 조건 밖 줄은 마디 → (원문 줄, 레인 순서)로 정렬하고, 조건 블록은 원문 순서 그대로 **덩어리째** 내보내 조건 밖 줄이 `#IF`~`#ENDIF` 사이로 끼어들지 않게 합니다(`GroupConditionalBlocks`). 마디 안 위치는 분모의 최소공배수(최대 1920)로 분할하고, 최소공배수가 1920 을 넘으면 반올림하지 않고 상한 안에 드는 노트끼리 묶어 같은 마디·채널 줄을 나눠 씁니다(`SplitByResolution`). 또 같은 마디·레인·자리에 노트가 둘 이상이면 덮어쓰지 않고 여러 `#MMMCC:` 줄로 나누어 씁니다. |
| **[SafeFileWriter.cs](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs)** | 같은 폴더의 임시 파일에 끝까지 쓴 뒤에만 원본과 바꿔치기합니다(`File.Replace`). 직전 내용은 `.bak` 으로 남고, `Replace` 를 못 쓰는 드라이브에서는 `Move(overwrite)` 로 물러납니다. 백신·클라우드 동기화(OneDrive)의 일시적 잠금에 대비해 최대 3회 재시도 및 `.bak`·원본의 `ReadOnly` 속성을 자동 해제합니다(v0.1.9). 저장이 끝나면 같은 폴더에 남은 `<차트>.<32자리>.tmp`(저장 중 전원 차단 흔적) 중 1시간 넘은 것만 치웁니다(`CleanStaleTempFiles`, v0.1.8). |
| **[FolderMedia.cs](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs)** | 곡 폴더에서 차트 · 음원(OGG) · 영상을 고르는 규칙입니다. 폴더 이름과 같은 파일이 있으면 그것, 없으면 이름순 첫 번째. 폴더 열기와 건반 BMS 가져오기가 같이 씁니다. |
| **[WavKey.cs](../../muse%20dash%20bms%20editer/Services/WavKey.cs)** | base-36 키음 번호(`01`~`ZZ`, `001`~`ZZZ`)의 파싱 · 서식 · 자릿수 규칙을 한 곳에 둡니다. |
| **[FileAssociation.cs](../../muse%20dash%20bms%20editer/Services/FileAssociation.cs)** | `.bms` · `.bme` · `.bml` 확장자를 현재 사용자 레지스트리(`HKCU\Software\Classes`)에 등록/해제합니다. `Unregister()` 는 이 에디터가 등록한 연결만 지웁니다(다른 프로그램으로 이미 바뀐 확장자는 건드리지 않음). `RepairIfStale()` 은 시작할 때 **등록된 exe 가 사라졌을 때만** 지금 exe 로 다시 적어 업데이트로 끊긴 연결을 되살립니다(등록이 없거나 옛 exe 가 남아 있으면 건드리지 않음). |
| **[ShellNotify.cs](../../muse%20dash%20bms%20editer/Services/ShellNotify.cs)** | 파일 저장 시 Windows 탐색기에 `SHChangeNotify`(`FileChanged`) 로 알립니다. |
| **[NoteIconImage.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImage.cs)** | `NoteIcons.cs` 에서 분리한 그림 다듬기(그림자 제거 · 여백 자르기 · 해머 줄 제거와 세우기)입니다. 순수 픽셀 계산이라 카탈로그와 따로 둡니다. |
| **[NoteIcons.cs](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs)** | `#WAV` 파일명 앞 6자리 UID 에 대응하는 노트 아이콘(`note_icons/<UID>.png`)을 읽고(디스크/픽셀 처리는 락 밖에서 수행), 그림자 제거·여백 자르기를 거쳐 캐시합니다. 속도 2·3(`yy`)도 속도 1 아이콘·방향·배율로 매핑하며, 속도별 그림이 없으면 속도 1 비트맵을 **같이 씁니다**(해제할 때 중복을 걸러 한 번만 `Dispose`). 씬 전환(`0004yy`)에는 방향을 붙이지 않습니다. |
| **[NoteIconImporter.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImporter.cs)** | Spine Support Tool 렌더 폴더에서 게임 노트·보스·하트·음표·씬 전환 PNG 를 찾아 `%LOCALAPPDATA%\muse dash bms editer\note_icons` 에 UID 이름으로 복사합니다. |
| **[NoteSpeed.cs](../../muse%20dash%20bms%20editer/Services/NoteSpeed.cs)** | 뮤즈 대시 노트의 속도(1~3) 판별 및 변환 규칙(`NoteSpeed`)을 담습니다. |
| **[SceneSwap.cs](../../muse%20dash%20bms%20editer/Services/SceneSwap.cs)** | `SceneUid.Of`(파일명 앞 6자리 UID 추출, `NoteIcons.UidOf`·`WavSearch` 가 같이 씀), 구간 씬·속도 바꾸기(`SceneWavResolver`)와 시작/복귀 씬 전환 노트(`0004xx`) 계산을 맡습니다. |
| **[AppSettings.cs](../../muse%20dash%20bms%20editer/Services/AppSettings.cs)** | 켤 때마다 기본값으로 돌아가면 곤란한 값(줌 · 보기 방향 · 동그라미 모양 · `ShowNoteSpeed` · 재생 배속 · 키음 음량 · 창 위치 · 최근 파일 10개)을 `%LocalAppData%\muse dash bms editer\settings.json` 에 보관합니다. 스키마 버전·범위 보정(`Sanitize`)·손상 파일 백업(`.corrupt.bak`)을 지원하며, 실제 앱에서만 쓰고(`EnableDesktopServices`) 헤드리스 테스트는 건드리지 않습니다. 이 버전이 모르는 칸은 `UnknownFields`(`[JsonExtensionData]`)로 들고 있다가 그대로 다시 쓰고, 새 버전의 스키마 번호를 낮추지 않아 **버전을 오가도 설정이 지워지지 않습니다**. 하루 지난 `settings.json.*.tmp` 는 읽을 때 치웁니다(v0.1.8). |
| **[AutoSaveStore.cs](../../muse%20dash%20bms%20editer/Services/AutoSaveStore.cs)** | `%LocalAppData%\muse dash bms editer\` 아래에 세션별 자동 저장(`autosave\`, 최근 5벌, `session.lock` 보호)과 저장 전 백업(`backups\`, 최근 10세대 + `original.bms`)을 원자적으로 기록·복구·정리합니다. `meta.json` 이 없거나 깨졌어도 차트가 있으면 "제목 없음"·노트 수 알 수 없음(-1)으로 복구 목록에 올리고, 차트도 잠금도 없는 하루 지난 빈 폴더는 치웁니다(v0.1.8). |
| **[CrashLog.cs](../../muse%20dash%20bms%20editer/Services/CrashLog.cs)** | 예기치 못한 예외를 `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss-fff.log` 에 스레드 안전하게 기록하고 최근 20개만 유지합니다. |

### 2-2. 시간축 · 되돌리기

| 파일명 | 역할 및 핵심 기술 |
| :--- | :--- |
| **[ChartTimeline.cs](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs)** | **"마디 위치 ↔ 초" 변환을 맡는 유일한 곳**입니다. 기본 식은 `tick × 240 / bpm` 이고, 마디 길이 배율(`#xxx02`)과 BPM 변화(`#xxx03`/`#xxx08`)를 마디 경계마다 누적해 둡니다. 격자선 · 노트 · 클릭 · 재생 · 키음이 모두 여기에 묻습니다. → [bpm_sync_principles.md](bpm_sync_principles.md) |
| **[EditHistory.cs](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)** | 되돌리기 / 다시 하기 칸입니다. 편집 직후의 문서를 통째 복제한 스냅샷(`EditSnapshot`)을 최대 100칸 쌓되, 칸들에 담긴 노트 수 합이 `MaxTotalNotes`(60만)를 넘으면 오래된 칸부터 버립니다(최소 `MinDepth` 10칸은 유지). 명령마다 역연산을 적지 않으므로 빠뜨릴 편집 경로가 없습니다. |

### 2-3. 오디오

| 파일명 | 역할 및 핵심 기술 |
| :--- | :--- |
| **[OggDecoder.cs](../../muse%20dash%20bms%20editer/Services/OggDecoder.cs)** | 배경 음악(OGG)을 NVorbis 로 한 번만 PCM16 으로 풉니다. 재생과 파형이 같은 결과를 나눠 씁니다. 디코더가 예상보다 많이/적게 내보내도 배열을 맞추고 길이를 실제 표본 수로 다시 잡습니다. |
| **[OggAudioPlayer.cs](../../muse%20dash%20bms%20editer/Services/OggAudioPlayer.cs)** | `winmm.dll` 의 `waveOut` 을 `[LibraryImport]` 로 직접 불러 재생합니다. 재생 배속은 장치 샘플레이트를 바꿔 구현하므로 음정이 같이 내려갑니다. 재생 위치는 벽시계가 아니라 장치에 묻습니다(`GetPlayedSeconds`). |
| **[OggPeakLoader.cs](../../muse%20dash%20bms%20editer/Services/OggPeakLoader.cs)** | 파형 막대(초당 80칸, 32~100,000칸)와 온셋을 만듭니다. 온셋은 화면에 그리지 않고 ⚡ 오프셋 자동 맞춤(`TryDetectAudioOffsetMs`)에만 씁니다. "버킷 i = i × 길이 ÷ 개수 시점"이라는 규칙(`GetBucketRatio` / `GetBucketRange`)을 여기 한 곳에만 둡니다. |
| **[IbmscBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/IbmscBpmDetector.cs)** | iBMSC MD 의 BPM 자동 측정을 숫자가 같게 옮긴 것입니다. 원본과 다른 점은 범위(60~199.99)와 0.01 간격뿐이고, cos 만 쓰는 점수 식의 한계(위상이 어긋나면 엉뚱한 BPM, 믿을 수 없는 소수점)도 그대로 둡니다. |
| **[PreciseBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/PreciseBpmDetector.cs)** | 소수점까지 재는 BPM 측정입니다. 다섯 대역 어택 곡선(`BuildOnsetCurve`, 5ms 칸)에 복소 지수 내적 크기 + 2·4배 박 가중을 씁니다. 어택 곡선은 `GridFitAdvisor` 와 같이 씁니다. |
| **[GridFitAdvisor.cs](../../muse%20dash%20bms%20editer/Services/GridFitAdvisor.cs)** | "파형으로 맞춰도 되나 / 소리로 들어야 하나"를 고릅니다. 8마디 구간마다 어택이 16분 격자 한쪽으로 몰렸는지 보고, 25ms 이상 같은 쪽으로 밀린 구간이 3개 이상 이어지면 `Listen`. 숫자는 일부러 보여 주지 않습니다. |
| **[KeySoundPlayer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) · [KeySoundPlayer.Mixer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.Mixer.cs)** | 키음 믹서입니다. 미리 풀어 둔 PCM 을 자기 `waveOut` 스트림(44.1kHz 스테레오, 약 23ms 버퍼 3개, 최대 64보이스)에 더해 내보내므로 화음과 긴 키음이 끊기지 않습니다. 워커 루프·게인/클램핑·네이티브 `waveOut` 호출은 `.Mixer.cs` 에 있습니다. 장치 오류 시 자동 재오픈하며, 디코딩에 실패한 파일만 Win32 `PlaySound` 로 물러납니다. 디코딩 실패(잠긴 파일·깨진 파일)는 영구히 캐시하지 않고 2초 뒤 다시 읽습니다(v0.1.8). |
| **[AudioOutput.cs](../../muse%20dash%20bms%20editer/Services/AudioOutput.cs)** | 장치로 나가는 소리를 통째로 끄는 스위치입니다. 테스트와 자동 실행용이며 앱 화면에는 없습니다. |
| **[StallDetector.cs](../../muse%20dash%20bms%20editer/Services/StallDetector.cs)** | 오디오 장치가 오류 없이 멈춘 것을 시간으로 알아챕니다. 키음 믹서(1초)와 배경음 재생(3초)이 같이 씁니다(v0.2.29). |
| **[WavDecoder.cs](../../muse%20dash%20bms%20editer/Services/WavDecoder.cs)** | 키음 WAV(8/16/24/32bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`)와 OGG 를 44.1kHz 16bit 스테레오로 풀고 선형 보간으로 리샘플링합니다. |

### 2-4. 홀드 짝 (`Services/Holds/`)

| 파일명 | 역할 및 핵심 기술 |
| :--- | :--- |
| **[GameProfileCatalog.cs](../../muse%20dash%20bms%20editer/Services/Holds/GameProfileCatalog.cs)** | exe 안에 넣은 `Profiles/*.json` 을 읽고, exe 옆 `profiles` 폴더가 있으면 같은 id 를 덮어씁니다. 규칙이 빠진 프로파일은 읽을 때 거절합니다. 차트 경로의 폴더 이름으로 게임을 추정합니다(`DetectFromPath`, 다운믹서가 씀). |
| **[HoldPairingEngine.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPairingEngine.cs)** | 규칙마다 해당 노트를 골라 `(조건 갈래, 레인)` 으로 묶고 시각 순으로 줄 세운 뒤 짝 방식을 적용합니다. `Chart.Notes` 는 건드리지 않고 편집마다 통째로 다시 계산합니다. |
| **[HoldRoleClassifier.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | 노트 하나가 시작 · 끝 · 짝 수열 구성원 중 무엇인지 가립니다(키음 값 / 파일명 키워드 / 파일명 UID / 파일명 기본 이름). 뮤즈 대시 UID 는 `UidTypeResolver` 가 **앞 4자리 → 3~4번째 자리** 순서로 읽습니다(하트 `0002xx` 가 홀드로 잡히지 않게). |
| **[HoldPolicies.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPolicies.cs)** | 게임 모드에서 옮겨 온 짝 방식 다섯 가지(`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`)와 진단 문구입니다. 뮤즈 대시는 `Alternate`(같은 채널에서 홀수=시작, 짝수=끝)입니다. |

### 2-5. 건반 BMS 다운믹스 (`Services/Downmix/`)

→ 사용법과 규칙은 [keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md)

| 파일명 | 역할 및 핵심 기술 |
| :--- | :--- |
| **[KeyboardChart.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChart.cs)** | 건반 차트에서 읽어 낸 노트(`KeyboardNote` — 채널, 위치, 일반/롱 시작/롱 끝)와 차트 요약(`KeyboardChart`)입니다. |
| **[KeyboardChartReader.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)** | 1P 건반 채널(`16 11 12 13 14 15 18 19`)을 읽습니다. 2P · `51~59` · `#LNOBJ` 는 읽지 않고, 게임 프로파일이 있으면 그 게임이 노트로 읽지 않는 채널도 버립니다. 롱노트는 프로파일의 짝 규칙(`HoldPairingEngine`)을 빌려 시작 · 끝 노트로 표시합니다. |
| **[LanePlanner.cs](../../muse%20dash%20bms%20editer/Services/Downmix/LanePlanner.cs)** | 채널마다 지상 · 공중 · 번갈아를 정합니다. 채널 번호로 짐작 → 게임 화면 배치(`DownmixLayout`)로 덮기 → 지상 비율이 45~55% 밖이면 무거운 레인을 번갈아로 돌리기, 세 단계입니다. |
| **[DownmixEngine.cs](../../muse%20dash%20bms%20editer/Services/Downmix/DownmixEngine.cs)** | 노트를 지상(`13`) · 공중(`14`)에 놓습니다. 자리가 차면 반대 레인으로 옮기고, 둘 다 차거나 홀드가 지나는 중이면 버립니다. 홀드의 시작 · 끝은 같은 레인에 붙여 짝 순서가 엇갈리지 않게 합니다. 결과 창에 쓸 숫자(`DownmixReport`)도 만듭니다. |
| **[MuseDashKeyResolver.cs](../../muse%20dash%20bms%20editer/Services/Downmix/MuseDashKeyResolver.cs)** | 변환된 노트에 붙일 키음 번호를 마련합니다. 가져오기는 `CreateDefinitions` 로 빈 번호에 1번 씬 노트 정의 6개를 새로 적습니다. `Resolve`(이미 있는 키음 표에서 찾기)는 지금 `HasMuseDashKeysounds` 와 테스트에서만 씁니다. |

---

## 🎮 3. Profiles (게임 규칙 JSON, exe 안에 포함)

| 파일명 | 쓰는 곳 |
| :--- | :--- |
| **[muse_dash.json](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json)** | **에디터의 홀드 · 샌드백 짝 검사가 쓰는 유일한 프로파일**입니다(`MainWindowViewModel.Holds`). UID 표와 `Alternate` 규칙이 들어 있습니다. |
| [startrail.json](../../muse%20dash%20bms%20editer/Profiles/startrail.json) · [gunvolt.json](../../muse%20dash%20bms%20editer/Profiles/gunvolt.json) · [stargazer.json](../../muse%20dash%20bms%20editer/Profiles/stargazer.json) · [deflate.json](../../muse%20dash%20bms%20editer/Profiles/deflate.json) · [unbeatable.json](../../muse%20dash%20bms%20editer/Profiles/unbeatable.json) | **건반 BMS 가져오기가 원본 차트를 읽을 때만** 씁니다. 롱노트 규칙과 근거 코드(`source`)가 들어 있으며, 위 5종 프로파일 모두 화면 배치(`downmix`)가 포함되어 있습니다. |

---

## 🖥️ 4. ViewModels (MVVM 뷰모델)

`MainWindowViewModel` 은 partial 파일 14개로 나뉘어 있습니다.

| 파일명 | 역할 및 특징 |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs)** | 중심입니다. 헤더 · 격자 설정 바인딩, 시간축(`Timeline`), 마디 수(음원과 차트 중 큰 쪽을 바닥으로), 음원 오프셋과 자동 맞춤(`TryDetectAudioOffsetMs`), 변경 표시(`IsDirty`)와 제목 표시줄, `Dispose` 를 맡습니다. |
| **[MainWindowViewModel.AudioEnd.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.AudioEnd.cs)** | 음원이 끝난 뒤에 놓인 노트의 개수와 시작 마디를 상태 표시줄에 알립니다(v0.2.26). |
| **[MainWindowViewModel.Editing.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | 노트 배치 · 삭제 · 이동(하나라도 못 가면 전부 제자리) · 마디 복제 · 키음 일괄 교체 · 선택입니다. **모든 편집이 `NotifyNotesChanged` 를 지나며**, 여기서 되돌리기 기록과 홀드 짝 재계산이 같이 돕니다. |
| **[MainWindowViewModel.Editing.Extended.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.Extended.cs)** | 전체 선택(`Ctrl+A`) · 잘라내기(`Ctrl+X`) · 복사(`Ctrl+C`) · 커서 위치 붙여넣기(`Ctrl+V`) · 좌우 반전(`Ctrl+M`) · 현재 격자 정렬(`Ctrl+Q`) 및 드래그 편집을 한 번의 되돌리기 단위로 묶는 편집 배치(`Begin/CommitNoteEditBatch`)입니다. |
| **[MainWindowViewModel.History.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs)** | 되돌리기 / 다시 하기 명령과 스냅샷 뜨기 · 되살리기입니다. 노트 · 키음 표 · 선택을 담고, 건반 BMS 가져오기를 되돌릴 때만 헤더 · 보존줄까지 문서 전체를 되살립니다. |
| **[MainWindowViewModel.Holds.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | `muse_dash` 프로파일로 짝을 다시 읽고(`RecomputeHolds`), 격자에 줄 몸통(`HoldLinks`) · 경고 노트(`HoldProblemNotes`) · 상태줄 요약 · 검사기 목록을 내놓습니다. |
| **[MainWindowViewModel.Loop.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 구간 반복(A-B)입니다(rhythm bms editer 에서 옮겨 옴). 구간은 초가 아니라 **마디 위치**(`LoopStartPosition`/`LoopEndPosition`, 없으면 `NaN`)로 들고 있어 BPM·오프셋을 바꿔도 같은 마디를 가리킵니다. 커서 → 마디는 `PlaybackPositionSeconds + AudioOffsetSeconds` 입니다(붙여넣기와 같은 식). 재생 쪽은 `TryGetLoopSeconds`(음원 시각, 음원 끝에서 자름)·`ShouldWrapLoop`·`LoopPlayStart` 를 `Playback` 이 부릅니다. 파일에 쓰지 않고 `ResetDocumentState` 가 지웁니다. |
| **[MainWindowViewModel.Playback.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | 재생 / 정지, 스크럽(드래그 중엔 커서만, 뗄 때 한 번 재생), 16ms 타이머로 장치 재생 위치를 읽어 커서를 옮기고, 그 구간의 노트 키음을 이진 탐색으로 찾아 울립니다. 울릴 구간은 `KeySoundWindow` 가 정합니다: 장치 위치가 뒤로 튀면 비우고, 타이머가 늦게 돌면 최근 0.25초만 울려 몰아 울림을 막습니다. |
| **[MainWindowViewModel.FileIO.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | BMS 열기 / 저장(원본 인코딩으로 못 담는 글자가 생기면 UTF-8 로 물러나고 알림), OGG 비동기 로드(실패해도 기존 음원 유지), 영상 연결, 새로 만들기입니다. 헤더를 화면으로 옮기는 `PullHeaderFromChart` 와 그 반대인 `CopyHeaderTo` 가 여기 있습니다. |
| **[MainWindowViewModel.Downmix.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs)** | 건반 BMS 가져오기입니다. 조건 블록 차트는 거절하고, 노트 정의를 만들고, 덮어쓰기 확인을 받은 뒤 문서를 통째로 갈아 끼우며(되돌리기 한 칸), 원본 폴더의 음원 · 영상을 같이 엽니다. 결과 창 문구(`DescribeDownmixReport`)도 만듭니다. |
| **[MainWindowViewModel.AutoSave.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.AutoSave.cs)** | 주기적 자동 저장 타이머, 비상 저장(`EmergencySave`), 복구(`RecoverAutoSave`), 외부 수정 감지(`HasExternalChange` / `ShouldNotifyExternalChange`), 설정 적용/저장을 맡습니다. |
| **[MainWindowViewModel.Scenes.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Scenes.cs)** | 구간 씬 바꾸기(`ConvertSectionToScene`)입니다. 마디 범위 안의 노트를 고른 씬의 같은 키음으로 바꾸고, 시작·복귀 씬 전환 노트를 넣습니다(새 `#WAV` 가 생겨도 되돌리기 한 칸). |
| **[MainWindowViewModel.Speed.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Speed.cs)** | 노트 속도 일괄 바꾸기(`ConvertNotesToSpeed`)입니다. 고른 노트들을 대상 속도(1~3)의 키음으로 바꾸고 필요하면 `#WAV` 정의를 추가합니다(되돌리기 한 칸). |
| **[MainWindowViewModel.Wavs.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Wavs.cs)** | 키음 목록(`WavList`), 노트 그림 백그라운드 빌드·교체(`RefreshNoteIcons` / `ReloadNoteIcons`), 키음 일괄 추가·삭제(`AddWavs` / `RemoveWavAsync`)를 맡습니다. |
| **[ControlPanelViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)** | 🎛️ 컨트롤 패널입니다. `NoteStatsViewModel` 의 집계를 물려받아, 고른 레인 · 키음 줄의 노트를 격자에서 선택하고 그 자리로 스크롤하며, 미리듣기 · 번호 일괄 교체 · 확인 후 일괄 삭제를 합니다. |
| **[NoteStatsViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteStatsViewModel.cs)** | 📊 통계 창(보기 전용)입니다. 실제로 쓰인 레인 · 키음별 노트 수를 한 번의 루프로 셉니다. 집계 규칙은 여기 한 곳뿐입니다. |
| **[NoteSearchViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 검색 / 삭제 / 교체 창입니다. 마디 범위 · 키음 번호 범위 · 레인 · 선택 상태로 노트를 찾아 선택 · 삭제 · 번호 변경 · 마디 옮겨 복사를 합니다. |
| **[WavPaletteViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 키음 팔레트 창입니다. 메인 뷰모델의 `SelectedWavItem` 을 그대로 읽고 써서 사이드바 목록과 늘 같은 붓을 가리킵니다. 검색어 필터와 보기 크기 4단계가 있습니다. |
| **[WavTraitFilter.cs](../../muse%20dash%20bms%20editer/ViewModels/WavTraitFilter.cs)** | 🎨 팔레트와 🎛️ 컨트롤 패널이 같이 쓰는 드롭다운 필터 4개(씬 · 종류 · 위치 · 스피드)입니다. |
| **[OwnerObservingViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | 보조 창 뷰모델의 바탕입니다. 메인 뷰모델 구독과 창을 닫을 때의 구독 해제를 짝으로 묶어 둡니다. |
| **[BulkObservableCollection.cs](../../muse%20dash%20bms%20editer/ViewModels/BulkObservableCollection.cs)** | 항목을 통째로 갈아 끼우고 알림은 한 번(`Reset`)만 내는 컬렉션입니다. 차트를 열 때 키음 수만큼 재집계가 돌던 것을 막습니다. |

---

## 🎨 5. Views & Controls (화면)

| 파일명 | 역할 및 렌더링 메커니즘 |
| :--- | :--- |
| **[MainWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml)** | 최상위 창입니다. 메뉴 · 도구 모음 · 격자와 파형 · 오른쪽 패널(홀드 검사기, 영상, 헤더, 격자 설정, 음원 오프셋, 키음 목록) · 상태줄로 이뤄집니다. 창 전체 단축키(Ctrl+N/O/S/Z/Y, Space, Delete, 방향키, Esc), 저장 안 한 채 닫을 때의 3지선다, 보조 창을 종류당 하나만 띄우기, 가운데 버튼 스크럽, 재생 커서 따라가기를 처리합니다. |
| **[TimelineControlBase.LoopRegion.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | 구간 반복 띠와 A·B 선을 격자와 파형이 같은 식으로 그립니다. 마디 위치 → 좌표는 노트와 같은 규칙(`MeasurePositionToTimeline`)입니다. 띠는 격자선 아래, 선은 격자선 위에 그려 마디선에 가리지 않게 하고, "A"/"B" 글자는 첫 레인 노트를 덮지 않도록 파형에만 씁니다. |
| **[TimelineControlBase.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs)** | 격자와 파형이 같이 쓰는 바탕입니다. 줌 · BPM · 시간축 속성, 타임라인 길이 식(`ComputeTimelineLength` — 메인 창도 이것을 부릅니다), 격자선 열거(`EnumerateGridLines`), 음원 오프셋을 반영한 비율 변환(`AudioRatio`), 재생 커서와 BPM 변경 번쩍임을 그립니다. → [grid_specification.md](../specifications/grid_specification.md) |
| **[NoteGridControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs) · [Icons](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.Icons.cs) · [Input](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.Input.cs) · [Rendering](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.Rendering.cs)** | 격자판과 노트를 그립니다(속성·캐시 `.cs`, 그림·배지 `.Icons.cs`, 포인터·선택·드래그 `.Input.cs`, 렌더 루프 `.Rendering.cs`). 홀드 · 샌드백 몸통(노랑 · 분홍)을 노트보다 먼저 그리고, 짝이 어긋난 노트에 주황 점선을 두릅니다. 좌클릭 배치(격자 스냅 on/off), 우클릭 삭제, 드래그 선택(Ctrl/Shift 로 더하기, 사각형 시간 구간만 이진 탐색)을 받습니다. 격자·노트는 **보이는 구간만** 그리고(배경 사각형은 클릭을 받아야 해서 자르지 않음), 렌더·클릭마다 `CaptureAxis()`/`CaptureNoteStyle()` 로 속성을 한 번만 읽습니다. 노트 그림 오른쪽 위에 등장 방향 삼각형을 얹고(속도 동그라미는 방향을 흐려서 뺐습니다), `ShowNoteSpeed` 가 켜져 있으면 왼쪽 위에 속도 숫자 배지를 따로 그립니다(기본 꺼짐, `settings.json` 에 저장). |
| **[OggWaveformControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/OggWaveformControl.cs)** | 음원 파형 막대와 마디 번호 · 초 라벨(`#003 (5.7600s)`)을 그립니다. 온셋 세로선은 판단을 흐려 지웠습니다(다시 넣지 않음). 좌클릭 · 드래그로 재생 위치를 옮깁니다. |
| **[VideoPreviewControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)** | WebView2 창을 격자 옆에 붙여 영상을 띄우고(비디오 로드 시 지연 초기화), 가상 호스트로 로컬 파일을 열며, 재생 위치를 0.2초마다 맞춥니다. → [video_ogg_principles.md](video_ogg_principles.md) |
| **[NumberBox.cs](../../muse%20dash%20bms%20editer/Views/Controls/NumberBox.cs)** | Avalonia 12 `NumericUpDown` 의 UIA `decimal` 예외를 우회하기 위한 숫자 입력 컨트롤입니다. |
| **[ConfirmWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml)** | 확인/취소 · 알림 전용 · 저장/저장 안 함/취소 3지선다를 모두 맡는 대화상자입니다. 창을 그냥 닫으면 언제나 "취소"입니다. |
| **[ControlPanelWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ControlPanelWindow.axaml)** | 🎛️ 컨트롤 패널 창(모드리스)입니다. 목록 항목에는 명령을 걸지 않고, 누르는 것은 전부 목록 밖 버튼입니다. |
| **[NoteSearchWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml)** | 🧰 검색 / 삭제 / 교체 창(모드리스)입니다. Esc 로 닫힙니다. |
| **[NoteStatsWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteStatsWindow.axaml)** | 📊 통계 창(모드리스, 보기 전용)입니다. |
| **[WavPaletteWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/WavPaletteWindow.axaml)** | 🎨 키음 팔레트 창(모드리스)입니다. 여러 WAV 를 한 번에 추가할 수 있습니다. |

`MainWindow` 코드비하인드는 역할별 partial 파일 6개로 나뉘어 있습니다(동작은 그대로, 한 파일이 1,100줄이던 것을 쪼갰습니다).

| 파일 | 맡은 일 |
| :--- | :--- |
| `MainWindow.axaml.cs` | 생성자 · 뷰모델 연결 · 창 닫기 확인 · 뷰모델 속성 변화에 따른 격자 방향·스크롤·재생 커서 따라가기 |
| `MainWindow.Files.cs` | 열기 · 저장 · 폴더/음원/영상 불러오기 · 건반 BMS 가져오기 · 키음 추가 · 파일 연결 |
| `MainWindow.Keyboard.cs` | 단축키 (터널 단계 Space, Ctrl 조합, 격자 편집 키, 한 키 단축키) |
| `MainWindow.Tools.cs` | 모드리스 보조 창(검색·통계·컨트롤 패널·키음 팔레트) 띄우기, 노트 그림 가져오기 |
| `MainWindow.Scrub.cs` | 파형·격자 위 마우스 스크럽, 재생 중 클릭으로 멈추기 |
| `MainWindow.Desktop.cs` | 실제 앱에서만 켜는 서비스(설정·자동 저장·끌어다 놓기·단일 인스턴스 수신·외부 변경 감지) |

---

## 🚀 6. 앱 진입점 · 배포

| 파일명 | 역할 |
| :--- | :--- |
| **[Program.cs](../../muse%20dash%20bms%20editer/Program.cs)** | Avalonia 앱을 띄웁니다. 처리되지 않은 예외는 `%LocalAppData%\muse dash bms editer\logs\` 에 남깁니다(`Services/CrashLog.cs`, 최근 20개만 남기고 오래된 `crash-*.log` 는 지웁니다). **단일 인스턴스**: 이름 있는 뮤텍스(`Local\MuseDashBmsEditer_SingleInstance`)로 이미 떠 있는 창을 찾고, 있으면 명령줄 차트 경로를 세션별 이름 있는 파이프(`MuseDashBmsEditer_IpcPipe_{SessionId}`)로 넘기고 종료합니다. 받은 쪽은 `App.RaiseExternalOpenRequested` 로 차트를 엽니다. |
| **[App.axaml / .cs](../../muse%20dash%20bms%20editer/App.axaml)** | Fluent 테마를 걸고 메인 창을 만듭니다. |
| **[personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml)** | 1번 개인용(`muse dash 1 bms editer 1.exe`, 에셋 내장) · 2번 릴리즈용(`muse dash 1 bms editer 2.exe`, 에셋 분리) 단일 exe 배포 프로필입니다. |

---

## 🐍 6-1. CLI 보조 유틸리티 (`tools/`)

| 파일명 | 역할 |
| :--- | :--- |
| **[downmix_variety_master.py](../../tools/downmix_variety_master.py)** | 건반 BMS(식스타 게이트 등)를 뮤즈 대시 2레인(`hwa2.bms`)으로 변환하는 오가닉 다운믹스 CLI입니다. 프레이즈 클러스터링, 롱스팬 섹션 테마, 보스 연출, 클라이맥스 씬 전환, 1920 초과 마디 분할을 지원합니다. |
| **[convert_circle_cover.py](../../tools/convert_circle_cover.py)** | 곡 폴더의 `cover.png` 를 `cover_orig.png` 로 백업한 뒤 중앙 1:1 크롭 및 4배 슈퍼샘플링 원형 마스크를 원자적으로 적용하는 Python CLI입니다. |

---

## 🧪 7. 테스트 (`muse dash bms editer.Tests/`)

xUnit + Avalonia Headless 입니다(**771개** 테스트, v0.2.40 기준). 헤드리스 창은 디스패처 스레드 하나를 공유하므로 병렬 실행을 끕니다(`AssemblyInfo.cs`, `HeadlessAppFixture.cs`, `HoldTestSupport.cs`).

| 묶음 | 파일 |
| :--- | :--- |
| 파일 왕복 · 저장 안전 | `BmsRoundTripTests` · `RoundTripCleanlinessTests` · `SaveIntegrityTests`(조건 블록 포함) · `EncodingDetectionTests` · `AudioOffsetTests` |
| 시간축 · 격자 · 파형 | `ChartTimelineTests` · `GridLineTests` · `WaveformTimeAxisTests` · `TimelineRenderingTests`(겹 컨트롤·뷰포트) |
| BPM · 격자 판정 | `IbmscBpmDetectorTests` · `GridFitAdvisorTests` · `GridFitAdviceUiTests` |
| 자동 저장 · 설정 | `AutoSaveAndSettingsTests` |
| 편집 · 되돌리기 · 변경 표시 | `NoteEditingTests` · `EnhancedEditingTests` · `UndoRedoTests` · `DirtyTrackingTests` |
| 홀드 짝 | `HoldPairingTests` · `HoldRenderingTests`(픽셀) · `HoldPanelSmokeTests` |
| 노트 그림 · 씬 · 속도 · 필터 | `NoteIconTests` · `NoteIconImporterTests` · `NoteSpeedTests` · `SceneConvertTests` · `WavSearchTests` |
| 다운믹스 | `DownmixTests` · `DownmixRealChartTests` |
| 창 · 보조 창 | `WindowSmokeTests` · `UndoUiSmokeTests` · `ControlPanelTests` · `LoadPerformanceTests` |
| 오디오 · 내성 · 기타 | `KeySoundPlayerTests` · `PlaybackSpeedAndKeySoundTests` · `LoopPlaybackTests`(구간 반복: 실제 재생 되돌아감·`[`/`]`/`L` 키·띠 픽셀) · `FolderMediaTests` · `AuditResilienceTests` · `AuditV017Tests` · `AuditV018Tests` · `AuditV019Tests` · `AuditV020Tests` · `AuditV021Tests` · `AuditV023Tests` · `AuditV024Tests` · `AuditV0216Tests` 부터 버전마다 한 묶음 · `RepositoryConsistencyTests`(버전·SDK·패키징 규칙·문서 링크) · `ChartFuzzTests`(무작위 차트 600개 열기→저장→열기) |

> `DownmixRealChartTests`, `DownmixTests`, `HoldPairingTests`, `NoteIconImporterTests` 의 "실제 차트/에셋" 테스트는 이 개발 PC 의 게임 폴더(`H:\…`)를 읽습니다.
> 폴더가 없는 PC 에서는 한 줄만 남기고 **통과로** 끝납니다(건너뜀으로 세지 않습니다).
