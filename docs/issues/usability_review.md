[한국어](usability_review.md) · [English](../../docs-en/issues/usability_review.md) · [日本語](../../docs-ja/issues/usability_review.md) · [简体中文](../../docs-zh-CN/issues/usability_review.md)

# 🧭 실사용 점검 — 쓰다가 걸리는 것들 (2026-09-24)

> [!NOTE]
> * 점검일: **2026-09-24** · 기준 커밋 `9a6a010` · 테스트 229개 전부 통과 상태에서 봤습니다
> * 방법: 소스 전체를 읽고, 의심 가는 조작은 **실제로 재현**했습니다(헤드리스 창에 마우스·키 입력을 넣거나, 파서를 실제 폴더에 돌림)
> * [known_issues.md](known_issues.md) 가 "코드가 틀린 것"을 모은다면, 이 문서는 **"코드는 맞게 도는데 쓰는 사람이 막히는 것"** 을 모읍니다.
>   이미 다른 문서에 있는 개선 후보(클립보드·드래그 이동·A-B 반복 등)는 다시 적지 않았습니다 → [맨 아래](#-이미-다른-문서에-있는-것)
> * 고쳐지기 전까지의 우회법은 [🧯 troubleshooting.md](../guides/troubleshooting.md) 에 있습니다.
> * **진행 표시 (2026-11-07, 커밋 `10d0e0e` 기준 코드 확인)** — ✅ = 고쳐짐, ◐ = 일부만 고쳐짐. 표시가 없는 항목은 이번에 다시 확인하지 않았습니다.
>   ✅ S-7 · ✅ U-10 · ◐ U-11 (`G`·`D` 키는 생김, ✏️ 전환 키·숫자키 격자 분할은 아직) · ✅ U-12 (오프셋 반영은 `10d0e0e`, 길이 공식은 그 뒤 `TimelineControlBase.ComputeTimelineLength` 한 곳으로) · ✅ U-13 ("파일 없음"은 기억하지 않음) · ◐ U-18 (통계·컨트롤 패널 `Esc` 닫기만)
> * **진행 표시 (2026-11-09, 커밋 `b253759`)** — ◐ S-1 (로그·계속 쓰기·믹서 예외 격리는 됨, **비상 저장은 S-3 과 함께 남음**) · ✅ S-2 · ✅ U-1 · ◐ U-2 (오른쪽 키음 목록만, 🎨 팔레트는 그대로) · ✅ U-3 · ✅ U-4 · ✅ U-5 · ✅ U-6 · ✅ U-7 · ◐ U-16 (정지 시 키음 끊기만, 음량 조절은 없음) · ◐ U-18 (같은 칸 다시 찍기 · 키음 여러 개 추가 · 검색 마디 범위)
> * **진행 표시 (2026-11-09, 커밋 `45cc589`)** — ✅ S-1 (비상 저장 포함) · ✅ S-3 · ✅ S-4 (`backups\` 10세대 + 열었을 때의 원본) · ✅ S-5 (20개 초과 시 확인) · ✅ S-8 · ✅ U-8 · ✅ U-9 · ✅ U-11 · ✅ U-14 · ✅ U-15 · ✅ U-16 · ✅ U-17 · ✅ U-18. 남은 것은 ◐ U-2 의 🎨 팔레트(문서 방향대로 키보드로 훑는 창으로 둠)입니다.
> * **추가 보강 (v0.2.3)** — ✅ S-1 (`Closed` 시 비상 저장·WebView 정리 및 재진입/비표시 창 가드) · ✅ U-6 (`Path.TrimEndingDirectorySeparator` 정규화 및 얕은/리파스 포인트 가드) · ✅ U-16 (자연 곡 종료 시 여운 유지, 수동 정지·새 파일 열기 시 즉시 중단) · ✅ [Audio] `KeySoundPlayer` 클리핑 없는 `int[]` 합산 및 `ResetDocumentState` 오디오 상태 일관화.

**두 묶음으로 나눕니다.**

* **🛡️ 안전장치 (S)** — 앱이 꺼지거나 잘못 눌러도 **작업이 남게** 하는 것. 한 곡에 약 4시간이 드는 도구라([authoring_time.md](authoring_time.md)) **가장 먼저** 합니다.
  번호는 처음 정리한 목록을 따릅니다. S-6 은 그 목록에서 빠진 번호라 비워 두었고, 이번 점검에서 더한 것이 S-8 입니다.
* **🧭 사용성 (U)** — 매일 걸리적거리는 것. 🥇 → 🥉 순으로 효과가 큽니다.

**확인** 칸 — 🔴 **재현함**(실제로 돌려서 확인) · 🟠 **코드로 확인**(코드를 읽어 확실함. 눌러 보면 바로 드러남)

**크기** 칸 — 고치는 데 드는 양입니다. **작음** = 한 파일 안 수십 줄, **중간** = 새 기능 하나

---

## 🎯 한눈에

### 🛡️ 안전장치 — 작업을 잃지 않게 ★ 가장 먼저 (묶어서 하루~이틀)

| # | 할 일 | 지금은 | 확인 | 크기 |
|:--:|:---|:---|:--:|:--:|
| [S-3](#s-3-자동-저장) | ✅ **자동 저장.** 60초마다 `%LocalAppData%\muse dash bms editer\autosave\` 에 저장(최근 5개). 다음 실행 때 복구 질문 | ~~`Ctrl+S` 뿐~~ → `45cc589` 구현 | 🟠 | 중간 |
| [S-1](#s-1-전역-예외-처리) | ✅ **전역 예외 처리.** UI 스레드·백그라운드 예외 포착, 로그 → 비상 저장 → 계속/종료 선택 | ~~처리기 없음~~ → `b253759`/`45cc589` 구현 | 🟠 | 중간 |
| [S-2](#s-2-로그-위치) | ✅ **로그 위치.** `%LocalAppData%\muse dash bms editer\logs\` 아래로 이동(최근 20개) | ~~exe 폴더 `crash.log`~~ → `b253759` 구현 | 🟠 | 작음 |
| [S-4](#s-4-bak-이-한-벌뿐이다) | ✅ **세대별 백업.** `backups\` 아래 최근 10세대 + 열었을 때의 `original.bms` 보관 | ~~`.bak` 하나 덮어쓰기~~ → `45cc589` 구현 | 🟠 | 작음 |
| [S-5](#s-5-일괄-작업에-확인창이-없다) | ✅ **일괄 작업 확인창.** 20개 초과 삭제·번호 변경 시 확인창 표시 | ~~바로 실행~~ → `45cc589` 구현 | 🟠 | 작음 |
| [S-7](#s-7-종료할-때-믹서-스레드와-경주한다) | ✅ **종료 크래시.** 믹서 스레드가 완전히 끝난 뒤에 버퍼를 해제 | ~~300ms 만 기다리고 해제~~ → `10d0e0e` 에서 스레드가 끝날 때까지 기다림 | 🟠 | 작음 |
| [S-8](#s-8-밖에서-고친-파일을-모르고-덮어쓴다) | ✅ **밖에서 고친 파일 감지.** 외부 수정 시 알림 및 저장/열기 보호 | ~~무조건 덮어씀~~ → `45cc589` 구현 | 🟠 | 작음 |

### 🥇 매일 부딪히고, 고치기 쉬운 것

| # | 무엇이 불편한가 | 확인 | 크기 |
|:--:|:---|:--:|:--:|
| [U-1](#u-1-space-가-방금-누른-버튼으로-간다) | ✅ (`b253759`) 버튼·체크박스 포커스 후 `Space` 가 재생으로 가도록 정리 | 🔴 | 작음 |
| [U-2](#u-2-붓을-고른-뒤-방향키가-붓을-바꾼다) | ◐ (`b253759`) 오른쪽 키음 목록 화살표 포커스 해결(🎨 팔레트는 키보드 탐색 유지) | 🟠 | 작음 |
| [U-3](#u-3-글자-칸에-커서가-있으면-ctrls-가-안-먹는다) | ✅ (`b253759`) 제목·BPM 칸 포커스 상태에서도 `Ctrl+S` 등 단축키 정상 동작 | 🟠 | 작음 |
| [U-4](#u-4-재생-중에-어디를-눌러도-멈춘다) | ✅ (`b253759`) 스크롤바·슬라이더 등 UI 조작 시 재생 유지 | 🟠 | 작음 |
| [U-5](#u-5-재생이-실패해도-아무-말이-없다) | ✅ (`b253759`) 오디오 장치 문제로 재생 실패 시 사용자 알림 표시 | 🟠 | 작음 |
| [U-6](#u-6-차트-폴더-아래를-전부-훑다가-못-열거나-멈춘다) | ✅ (`b253759`, v0.2.3 보강) 드라이브 루트·대용량 폴더에서 비동기·상한·정규화 탐색 적용 | 🔴 | 작음 |
| [U-7](#u-7-ctrlo-로-열면-재생도-음원도-그대로다) | ✅ (`b253759`, v0.2.3 보강) 새 차트/파일 열기 시 재생 중지 및 `ClearAudio()` 로 이전 음원 비우기 | 🟠 | 작음 |

### 🥈 작업 흐름을 줄여 주는 것

| # | 무엇이 불편한가 | 확인 | 크기 |
|:--:|:---|:--:|:--:|
| [U-8](#u-8-새-차트의-키음-표가-비어-있다) | ✅ (`45cc589`) 다른 차트에서 키음 표 가져오기 메뉴 추가 | 🟠 | 작음 |
| [U-9](#u-9-키음-파일이-없어도-목록에서-티가-안-난다) | ✅ (`45cc589`) 누락된 키음 파일 목록 표시 강화 | 🟠 | 작음 |
| [U-10](#u-10-검색-창의-롱-필터가-영원히-잠겨-있다) | ✅ (`10d0e0e`, `IsHoldNote` 사용) 검색 창의 "롱" 필터 활성화 | 🟠 | 작음 |
| [U-11](#u-11-이름에-적힌-단축키-g-d-가-없다) | ✅ (`10d0e0e`·`45cc589`) `G`·`D` 키, ✏️ 전환(`E`), 숫자키 격자 분할(`1~8`) 지원 | 🟠 | 작음 |
| [U-12](#u-12-가운데-버튼-스크럽이-오프셋만큼-어긋난다) | ✅ (`10d0e0e`, `ComputeTimelineLength`) 오프셋 반영 및 길이 공식 단일화 | 🟠 | 작음 |
| [U-13](#u-13-나중에-넣은-키음-파일은-다시-켜야-들린다) | ✅ (`KeySoundPlayer.GetOrLoad`) 파일 부재는 2초만 캐시하고 재시도(디코딩 실패 비캐시) | 🟠 | 작음 |

### 🥉 있으면 편한 것

| # | 무엇이 불편한가 | 확인 | 크기 |
|:--:|:---|:--:|:--:|
| [U-14](#u-14-설정이-저장되지-않는다) | ✅ (`45cc589`) 줌·보기 방향·배속·창 크기 등 `settings.json` 영속 저장 | 🟠 | 중간 |
| [U-15](#u-15-최근-파일끌어다-놓기가-없다) | ✅ (`45cc589`) 최근 파일 목록 및 창 드래그 앤 드롭 지원 | 🟠 | 작음 |
| [U-16](#u-16-키음-음량을-못-줄이고-정지해도-울린다) | ✅ (`b253759`·`45cc589`·v0.2.3) 키음 음량 슬라이더 및 수동 정지 시 `StopAll()` | 🟠 | 작음 |
| [U-17](#u-17-세로-줌이-두-배-폭뿐이다) | ✅ (`45cc589`) 세로 줌 범위 확대(`1~32`) 및 `Ctrl+휠` 줌 지원 | 🟠 | 작음 |
| [U-18](#u-18-자잘한-것) | ✅ (`b253759`·`45cc589`) 키음 다중 추가 · Esc 닫기 · 같은 칸 다시 찍기 · 마디 범위 상한(`9999`) · 버튼 문구 개선 | 🟠 | 작음 |

---

## 🛡️ 안전장치 상세

> [!IMPORTANT]
> **S-3 · S-1 · S-2 는 한 덩어리로 만드십시오.** 셋이 같은 폴더(`%LocalAppData%\muse dash bms editer\`)를 쓰고,
> S-1 의 "비상 저장"은 S-3 의 자동 저장 함수를 그대로 부르는 것이라 따로 만들면 두 벌이 됩니다.
> 이 폴더는 비디오 미리보기(WebView2)가 이미 쓰고 있는 자리입니다([`VideoPreviewControl`](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)).
> 원본 `bms editer` 앱과 구분하기 위해 현재 실제 코드에서는 `%LocalAppData%\muse dash bms editer\` 를 사용합니다.

### S-3. 자동 저장

* **지금** — 저장은 `Ctrl+S` 뿐입니다. 되돌리기(100칸)는 **편집 실수**를 막을 뿐, 앱이 꺼지면 되돌리기 기록째 사라집니다.
* **왜 문제인가** — 한 곡에 약 4시간입니다. 비정상 종료 한 번이면 마지막 저장 이후가 전부 사라지고, 사용자는 "자주 저장하기"라는 방어 비용을 내내 냅니다.
* **고칠 방향**
  1. `IsDirty` 일 때 **1~3분마다** `autosave\` 에 씁니다. 문서마다 **최근 몇 개**(예: 5개)만 남깁니다.
  2. 정상적으로 저장하거나(`MarkClean`) 저장 안 함으로 닫으면 그 문서의 자동 저장을 지웁니다. 그래서 **다음 실행 때 남아 있으면 곧 비정상 종료의 증거**입니다.
  3. 다음 실행 때 남은 것이 있으면 **"복구할까요?"** — 원본 경로 · 저장 시각 · 노트 수를 같이 보여 줍니다.
  4. 되돌리기 기록은 복구되지 않습니다. 복구한 상태가 되돌리기의 바닥입니다.
* ⚠️ **함정 — `#WAV` 상대 경로.** [`BmsWriter.Write`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) 는 **넘겨받은 저장 경로를 기준으로** 키음 상대 경로를 계산합니다.
  자동 저장 폴더를 넘기면 경로가 그 폴더 기준이 되어, 복구했을 때 키음이 하나도 안 붙습니다.
  내용은 **원본 차트 경로를 기준으로 만들고**(저장 경로 인자에 원본 경로) 파일만 자동 저장 폴더에 쓰십시오. 원본 경로는 옆에 작은 JSON 으로 적어 둡니다.
  복구할 때도 원본 폴더 기준으로 읽어야 하는데, [`BmsParser.Parse`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) 는 지금 **파일이 있는 폴더**를 기준으로만 읽으므로 "내용 + 기준 폴더"를 받는 입구가 하나 필요합니다.

### S-1. 전역 예외 처리

* **지금** — 예외를 한 곳에서 받는 처리기가 없습니다(`Dispatcher.UIThread.UnhandledException` · `AppDomain.CurrentDomain.UnhandledException` · `TaskScheduler.UnobservedTaskException` 모두 없음).
  * 메뉴·버튼 처리기 **12곳이 `async void`** 입니다(`MainWindow` 9 · `WavPaletteWindow` 1 · `VideoPreviewControl` 2). 여기서 예외가 하나 새면 앱이 그대로 꺼집니다.
  * 키음 믹서 스레드([`KeySoundPlayer.AudioLoop`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs))에는 반복문 전체를 감싸는 예외 처리가 없습니다. 백그라운드 스레드 예외는 **프로세스를 바로 끝냅니다.**
  * [`Program.Main`](../../muse%20dash%20bms%20editer/Program.cs) 의 `try/catch` 는 로그를 쓰고 **다시 던집니다.** 저장할 기회가 없습니다.
* **고칠 방향** — 순서는 **로그(S-2) → 비상 저장(S-3 함수) → 창**입니다.
  * UI 스레드 예외(`Dispatcher.UIThread.UnhandledException`): `e.Handled = true` 로 살릴 수 있으므로 **"저장하고 종료할까요? / 계속 쓰기"** 를 묻습니다.
  * 백그라운드 예외(`AppDomain…UnhandledException`): 살릴 수 없으므로 로그와 비상 저장만 하고 끝냅니다.
  * 비상 저장이 실패해도 다시 던지지 않습니다. 처리기 안의 실패가 원래 원인을 가리면 안 됩니다.
  * 믹서 스레드 반복문은 따로 `try/catch` 로 감싸 **소리만 끄고 앱은 살립니다.**

### S-2. 로그 위치

* **지금** — `crash.log` 를 **exe 폴더**(`AppDomain.CurrentDomain.BaseDirectory`)에 씁니다.
  * `Program Files` 처럼 쓰기 금지된 곳이면 `File.WriteAllText` 가 **`catch` 안에서** 예외를 던져 **원래 예외까지 가립니다.**
  * 매번 덮어써서 한 번치만 남고, `Main` 까지 올라온 예외만 적힙니다.
* **고칠 방향** (✅ 구현됨 — 폴더는 `muse dash bms editer`, 최근 20개 유지) — `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss.log` 에 쓰고, 쓰기 실패는 삼킵니다. S-1 처리기에서 씁니다.
  버전 · 열려 있던 파일 경로 · 마지막으로 누른 명령을 한 줄씩 같이 적으면 제보를 받았을 때 재현이 쉽습니다.

### S-4. `.bak` 이 한 벌뿐이다

* **지금** — [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) 가 `File.Replace` 로 `차트.bms.bak` **하나**를 남기고, 저장할 때마다 덮어씁니다.
  네트워크 드라이브처럼 `Replace` 가 안 되는 곳에서는 `.bak` 이 아예 안 남습니다.
* **왜 문제인가** — "잘못 저장한 것을 **두 번 저장한 뒤에** 알아채는" 순간 원래 내용이 없습니다. 되돌리기는 앱을 끄면 사라지므로 이 경우를 못 막습니다.
* **고칠 방향** — 둘 중 하나.
  * (가) `%LocalAppData%\muse dash bms editer\backups\<차트-해시>\yyyyMMdd-HHmmss.bms` 에 **최근 10개** (✅ 구현됨). 동시에 [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) 가 `File.Replace` 로 곡 폴더 옆에도 직전 `<차트>.bms.bak` 하나를 남깁니다.
  * (나) S-3 자동 저장이 세대를 맡고 `.bak` 은 그대로 둡니다.
  * 어느 쪽이든 **열었을 때의 원본**(첫 저장 직전 상태)은 따로 하나 남겨 두십시오. 가장 되돌리고 싶어지는 것이 그것입니다.

### S-5. 일괄 작업에 확인창이 없다

* **지금**
  * 🧰 검색 창의 **[삭제]** 와 **[번호 바꾸기]**, 🎛️ 컨트롤 패널의 **[일괄 교체]** 는 누르는 즉시 실행됩니다.
  * 🎛️ 컨트롤 패널의 **[일괄 삭제]** 만 먼저 물어봅니다([`DeleteWavNotesAsync`](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)).
* **왜 문제인가** — 레인 토글 하나를 빠뜨리는 식의 조건 실수 하나로 수백 개가 바뀝니다. 되돌리기로 살릴 수 있지만 **알아채야** 되돌립니다.
  바뀐 자리가 화면 밖이면 모르고 편집을 이어 가고, 그만큼 되돌리기가 멀어집니다.
* **고칠 방향** — 대상이 **일정 개수(예: 20개)를 넘으면** "노트 N개를 지웁니다 / 번호를 바꿉니다" 를 묻습니다.
  컨트롤 패널과 같은 방식(`Owner.ConfirmAsync`)으로 하고, 확인 창을 못 띄우면 **하지 않습니다.**
  실행한 뒤에는 바뀐 노트를 선택한 채 그 자리로 스크롤하면 결과를 바로 확인할 수 있습니다.

### S-7. 종료할 때 믹서 스레드와 경주한다

* **지금** — [`KeySoundPlayer.Dispose`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) 는 `_isDisposed` 를 세우고 믹서 스레드를 **300ms 만** 기다린 뒤,
  끝났든 안 끝났든 `CloseWaveOut()` · 네이티브 버퍼 `FreeHGlobal` · `_wakeEvent.Dispose()` 를 합니다.
  * 스레드가 아직 돌고 있으면 **해제된 버퍼에 쓰거나**(`Marshal.Copy`), 닫힌 장치 핸들로 `waveOut*` 를 부르거나, 버려진 이벤트를 기다리다 예외가 납니다.
  * `CloseWaveOut` 이 두 스레드에서 동시에 불릴 수 있습니다(`_waveOut` 에 잠금이 없음).
* **왜 문제인가** — 창을 닫을 때만, 그것도 오디오 드라이버가 늦게 돌아올 때만 나는 드문 경우입니다. 저장 확인은 이미 끝난 뒤라 파일은 안전합니다.
  하지만 백그라운드 스레드 예외라 종료 순간 **프로세스가 오류로 죽고**, S-1 이 생기면 이것이 **거짓 비상 저장**을 부릅니다.
* **고칠 방향** — 스레드가 **끝날 때까지** 기다리십시오. 반복문은 길어야 30ms 씩 잠들므로 곧 끝납니다.
  제한 시간을 둔다면, 시간 안에 안 끝났을 때는 **해제를 건너뜁니다**(종료 중 메모리 누수는 해가 없습니다).
  장치 정리는 믹서 스레드 한 곳에서만 하고, 이벤트는 스레드가 끝난 뒤에만 `Dispose` 합니다.

### S-8. 밖에서 고친 파일을 모르고 덮어쓴다

* **지금** — 파일을 연 뒤 밖에서 바뀌었는지 전혀 확인하지 않습니다(수정 시각 비교·`FileSystemWatcher` 모두 없음). 저장은 무조건 덮어씁니다.
* **왜 문제인가** — 이 에디터에는 곡 도중 BPM 변화를 넣는 화면이 없어서, 문서들이 **텍스트 편집기로 고치라고** 안내합니다
  ([release_checklist.md §6](../guides/release_checklist.md#6-곡-도중-bpm-변화) — `#xxx03` → `#xxx08`, [beat_sync_workflow.md](../guides/beat_sync_workflow.md) — `#00002` 첫 마디 길이).
  에디터를 띄워 둔 채 텍스트 편집기로 고치고 돌아와 `Ctrl+S` 를 누르면 **텍스트 편집기에서 고친 내용이 조용히 사라집니다.**
  `.bak` 에 한 번은 남지만, 다음 저장에서 그것마저 덮입니다(S-4).
* **고칠 방향** — 열 때와 저장할 때 파일의 **수정 시각·크기**를 기억해 둡니다. 저장 직전에 다르면
  **"밖에서 바뀌었습니다 — 덮어쓰기 / 다시 열기(에디터 편집 버림) / 취소"** 를 묻습니다.
  창이 다시 앞으로 올 때(`Activated`) 확인해 미리 알려 주면 더 좋습니다.
* **우회** — 텍스트 편집기로 고치기 **전에** 에디터에서 저장하고, 고친 **뒤에는** 에디터에서 그 파일을 다시 여십시오.

---

## 🥇 상세

### U-1. `Space` 가 방금 누른 버튼으로 간다

* **지금** — 도구 모음 버튼이나 오른쪽 패널 체크박스를 마우스로 누르면 **키 입력(포커스)이 그 버튼에 남습니다.**
  그 뒤의 `Space` 는 버튼이 먼저 받아서 **재생 대신 그 버튼을 다시 누릅니다.**
  헤드리스 창에서 ✏️ 를 클릭하고 `Space` 를 넣어 확인했습니다 — `IsEditMode` 가 `True → False` 로 되돌아갔습니다.
* **왜 문제인가** — `Space` 는 가장 자주 누르는 키입니다. ✏️ 를 켜고 `Space` 로 들어 보는 순간 편집 모드가 꺼지고,
  "가로 뷰로 돌리기" 뒤라면 화면이 뒤집히고, **열기** 뒤라면 파일 창이 또 뜹니다. 무엇이 일어날지 예측이 안 됩니다.
* **고칠 방향** — [`MainWindow.OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) 은 버블링이라 버튼이 먼저 먹습니다.
  창에 **터널 단계 `KeyDown` 처리기**를 달아 `Space` 를 글자 칸이 아니면 무조건 재생/정지로 받으십시오.
  또는 도구 모음·패널의 `Button`·`ToggleButton`·`CheckBox` 에 `Focusable="False"` 를 주십시오(마우스로만 쓰는 것들입니다).
  헤드리스 테스트로 막기 쉽습니다 — 이번에 쓴 확인 코드가 그대로 테스트가 됩니다.
* **우회** — 격자의 빈 자리를 오른쪽 클릭하고 `Space`.

### U-2. 붓을 고른 뒤 방향키가 붓을 바꾼다

* **지금** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) 은 포커스가 `ListBox` 안이면 방향키·`Delete` 를 그쪽에 넘깁니다.
  오른쪽 패널의 키음 목록도 `ListBox` 라서, 붓을 고른 직후 방향키는 **목록을 위아래로 옮기고 = 붓을 바꿉니다.** 🎨 팔레트도 같습니다.
* **왜 문제인가** — "붓 고르기 → 노트 고르기 → 방향키로 옮기기"가 흔한 순서인데, 가운데 단계에서 붓이 조용히 바뀝니다.
  다음에 찍는 노트가 **다른 종류**가 되고 화면에는 티가 안 납니다(종류가 파일명에만 있으므로).
* **고칠 방향** — 키음 목록을 **마우스로** 골랐으면 선택 직후 격자로 포커스를 돌려주십시오.
  키보드로 목록을 훑는 쓰임은 🎨 팔레트가 맡으면 됩니다.

### U-3. 글자 칸에 커서가 있으면 `Ctrl+S` 가 안 먹는다

* **지금** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) 이 포커스가 `TextBox` 안이면 **`Ctrl` 조합까지 전부** 건너뜁니다.
  제목·아티스트·레벨 칸과 **BPM·마디 수 같은 숫자 칸**(안에 `TextBox` 가 있음)이 모두 해당합니다.
* **왜 문제인가** — "BPM 을 고치고 바로 `Ctrl+S`" 가 **아무 일도 안 하는데 알림도 없습니다.** 저장된 줄 알고 넘어가기 쉽습니다.
* **고칠 방향** — `Ctrl+S` · `Ctrl+Shift+S` · `Ctrl+O` · `Ctrl+N` 은 `TextBox` 검사 **앞에서** 처리하십시오.
  `Ctrl+Z`/`Y` 는 글자 되돌리기와 겹치니 지금처럼 글자 칸에 두는 편이 맞습니다.
  숫자 칸(`NumberBox` / `NumericUpDown`)은 `Enter` 나 포커스를 잃을 때 값을 확정하므로, 저장·창 닫기 전에 포커스를 격자로 옮겨 **값을 확정한 뒤** 저장·종료 확인을 수행합니다.

### U-4. 재생 중에 어디를 눌러도 멈춘다

* **지금** — [`OnWindowPointerPressedTunnel`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) 이 창 전체의 클릭을 터널 단계에서 가로채
  재생 중이면 **무조건** 멈춥니다. 스크롤바·슬라이더·메뉴·목록을 눌러도 멈춥니다.
* **왜 문제인가** — 들으면서 스크롤바로 앞을 보거나, 배속·오프셋을 들으면서 조정하는 일이 안 됩니다.
  [박자 맞추기 가이드](../guides/beat_sync_workflow.md)가 "배속 먼저, 재생은 나중"이라는 요령을 따로 적어야 했던 이유입니다.
* **고칠 방향** — 멈추는 클릭을 **격자·파형 위(`EditorSurface`)** 로 좁히십시오. 스크롤바는 그 안에서도 빼야 합니다.
  배속은 이미 재생 중 변경을 받도록 되어 있습니다(`OnPlaybackSpeedChanged` → 80ms 뒤 재시작).

### U-5. 재생이 실패해도 아무 말이 없다

* **지금** — [`PlayFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs) 은 오디오 장치를 못 열면
  `LastErrorMessage` 에 사유를 담고 `false` 를 돌려줍니다. 그런데 **그 메시지를 띄우는 곳이 없습니다.**
* **왜 문제인가** — 장치가 없거나 다른 프로그램이 독점 중이면 `Space` 를 눌러도 반응이 없습니다. 사용자는 U-1 인지, 음원을 안 연 건지, 장치 문제인지 가릴 수 없습니다.
* **고칠 방향** — 재생 실패를 창에 알리는 이벤트를 두고 [`ConfirmWindow.ShowMessageAsync`](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml.cs) 로 띄우십시오.
  음원이 없어서 못 트는 경우도 "먼저 OGG 를 여십시오" 한 줄이면 됩니다.

### U-6. 차트 폴더 아래를 전부 훑다가 못 열거나 멈춘다

* **지금** — [`BmsParser.BuildFileNameIndex`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) 가 차트 폴더 아래를
  `SearchOption.AllDirectories` 로 **전부** 훑습니다. 이 방식은 권한 없는 폴더를 하나라도 만나면 예외를 던집니다.
  임시 폴더에 읽기 금지 하위 폴더를 만들어 실제 파서로 돌려 **`UnauthorizedAccessException` 으로 열기 실패**를 재현했습니다.
  이 PC 의 `H:\System Volume Information` 도 읽을 수 없는 폴더라, `H:\` 바로 아래에 둔 차트는 열리지 않습니다.
* **왜 문제인가** — 받은 차트를 바탕화면이나 드라이브 맨 위에 풀어 두고 여는 일은 흔합니다. 오류 문구가 영어 경로 오류라 원인을 짐작하기도 어렵습니다.
  폴더 아래가 크면 UI 스레드에서 다 훑을 때까지 **창이 멈춥니다**(`LoadBms` 는 동기).
* **고칠 방향** — `new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 }` 로 바꾸고,
  **적힌 경로에 파일이 없을 때만** 목록을 만들게 늦추십시오. 대부분의 차트는 적힌 경로 그대로라 훑을 일이 없습니다.
  [`KeyboardChartReader`](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)(건반 BMS 가져오기)도 같은 함수를 거치므로 같이 고쳐집니다.

### U-7. `Ctrl+O` 로 열면 재생도 음원도 그대로다

* **지금** — [`LoadBms`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) 는 재생을 멈추지 않고, 음원·영상도 건드리지 않습니다.
* **왜 문제인가**
  * 재생 중 `Ctrl+O` → 앞 곡 음원이 계속 나오고, **앞 곡 노트의 번호가 새 차트의 키음 표에서 소리를 찾아** 엉뚱한 소리가 납니다.
  * 다른 곡을 열어도 **앞 곡의 파형이 그대로** 남습니다. 마디 수도 앞 곡 길이에 맞춰 늘어난 채입니다.
* **고칠 방향** — `LoadBms` 첫머리에서 `StopPlayback(resetCursor: true)`.
  차트 폴더에 음원이 있으면 [`FolderMedia`](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs) 로 찾아 **같이 열거나 물어보십시오**. 폴더 열기·건반 BMS 가져오기는 이미 그렇게 합니다.

---

## 🥈 상세

### U-8. 새 차트의 키음 표가 비어 있다

* **지금** — **새로 만들기** 로 시작하면 `#WAV` 표가 비어 있습니다. 뮤즈 대시 노트를 찍으려면 UID 이름이 붙은 WAV 를 **하나씩** 골라 넣어야 합니다.
  그런데 [`ImportKeysoundsFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs) — **다른 뮤즈 대시 차트에서 키음 표를 통째로 가져오는 코드** — 가 이미 있고, **어디서도 부르지 않습니다.** (`HasMuseDashKeysounds` 도 마찬가지)
* **왜 문제인가** — "새 곡 = 새로 만들기 + OGG 열기" 흐름([README](../../README.md) "채보 하나를 만드는 흐름")의 첫 단계에서 막힙니다.
* **고칠 방향** — 편집 메뉴에 **"다른 차트에서 키음 표 가져오기..."** 를 달아 이 함수를 부르십시오.
  지금 표를 **통째로 갈아끼우므로**, 노트가 있으면 먼저 물어보는 확인이 필요합니다(S-5 와 같은 결). 되돌리기에는 키음 표도 담기므로 `Ctrl+Z` 로 돌아옵니다.

### U-9. 키음 파일이 없어도 목록에서 티가 안 난다

* **지금** — 키음 목록은 `#01: 파일이름.wav` 만 보여 줍니다. 파일이 실제로 있는지, 어느 폴더를 가리키는지는 안 보입니다.
* **왜 문제인가** — 차트를 옮기다 씬 WAV 폴더를 빠뜨려도 에디터에서는 **소리만 안 날 뿐** 이유가 안 보이고, 게임에 넣고 나서야 압니다.
* **고칠 방향** — 열 때 파일 존재를 한 번 확인해 없는 항목에 ⚠️ 를 붙이고, 도움말에 실제 경로를 보여 주십시오.
  📊 통계 창의 `(등록되지 않은 번호)` 옆에 **"파일 없음"** 칸을 두는 것도 같은 효과입니다.

### U-10. 검색 창의 "롱" 필터가 영원히 잠겨 있다

* **지금** — [`NoteSearchViewModel`](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs) 은 `NoteType.LongStart/LongEnd` 로 롱노트를 가립니다.
  이 에디터는 뮤즈 대시 노트를 **전부 `Normal`** 로 읽으므로(홀드는 파일명으로 정함) 이 필터는 절대 켜지지 않습니다.
  반대로 [`IsHoldNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs) 는 주석에 "검색·통계에서 쓴다"고 적혀 있는데 **부르는 곳이 없습니다.**
* **왜 문제인가** — "홀드만 골라서 지우기/옮기기/번호 바꾸기"가 뮤즈 대시에서 가장 쓸모 있을 필터인데, 자리만 있고 잠겨 있습니다.
* **고칠 방향** — `isLong` 을 `_owner.IsHoldNote(note)` 로 바꾸고, 짝이 하나라도 있으면 필터를 푸십시오. 이름도 "롱" → **"홀드·샌드백"** 이 맞습니다.

### U-11. 이름에 적힌 단축키 (G) (D) 가 없다

* **지금** — [MainWindow.axaml](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml) 의 체크박스 이름에 `(G)` `(D)` 가 붙어 있지만 `HandleEditorKey` 에 그 키가 없습니다.
  ✏️ 편집/선택 모드를 오가는 키도 없습니다.
* **왜 문제인가** — 적혀 있으니 눌러 보게 되고, 안 되면 "포커스 문제인가" 하고 헤맵니다(U-1·U-2 와 섞여서 더 헷갈림).
  ✏️ 는 가장 자주 오가는 스위치인데 매번 마우스로 눌러야 하고, 누르면 U-1 이 따라옵니다.
* **고칠 방향** — `G` = 격자에 맞추기, `D` = 수직위치 고정, `E`(또는 `Tab`) = ✏️ 전환. 격자 분할도 숫자키(`1`=4 · `2`=8 · `3`=12 · `4`=16 · `6`=24 · `8`=32)로 바꿀 수 있으면 잇단음 구간 왕복이 줄어듭니다.

### U-12. 가운데 버튼 스크럽이 오프셋만큼 어긋난다

* **지금** — 파형 스크럽은 [`AudioSecondsAtRatio`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) 로 오프셋을 빼는데,
  격자 위 가운데 버튼 끌기([`ScrubFromEditorSurface`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs))와 **재생바 따라가기**는 오프셋을 안 뺍니다.
  타임라인 길이 공식(`GetTimelineLength`)도 `TimelineControlBase.GetTimelineHeight` 와 **같은 식을 따로 한 벌** 들고 있습니다.
* **왜 문제인가** — 오프셋 +50ms 면 커서가 마우스에서 수십 픽셀 떨어진 곳에 섭니다. 오프셋을 재는 중에 가장 많이 쓰는 조작이라 더 거슬립니다.
* **고칠 방향** — 두 곳 모두 컨트롤의 규칙(`AudioRatio` / `AudioSecondsAtRatio`)을 쓰게 하고, 길이 공식은 한 곳으로 모으십시오.

### U-13. 나중에 넣은 키음 파일은 다시 켜야 들린다

* **지금** — [`KeySoundPlayer`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) 는 디코딩 결과를 파일 경로별로 기억하는데, **실패(파일 없음)도 `null` 로 기억**합니다.
  다른 차트를 열어도 이 기억은 안 비워집니다.
* **왜 문제인가** — "소리가 안 나네 → 폴더에 파일을 넣음 → 여전히 안 남" 이 됩니다. 파일을 넣은 게 틀렸다고 오해하기 쉽습니다.
* **고칠 방향** — 실패는 기억하지 말거나(다음 재생 때 다시 시도), 차트를 열 때 기억을 비우십시오.

---

## 🥉 상세

### U-14. 설정이 저장되지 않는다

세로·가로 줌, 가로 뷰, 동그라미 노트, 재생 배속, 키음 켜기/끄기, 재생바 따라가기, 팔레트 보기 크기, 창 크기·위치, 마지막으로 연 폴더가
**앱을 켤 때마다 기본값**입니다. 파일에 남는 것은 HEADER 와 오프셋뿐입니다.
→ `%LocalAppData%\muse dash bms editer\settings.json` 하나에 담아 두었다가 켤 때 읽습니다(✅ 구현됨). 🛡️ S-3 의 자동 저장 폴더와 같은 자리입니다.

### U-15. 최근 파일·끌어다 놓기가 없다

파일은 매번 대화상자로 찾아야 합니다. 이어서 작업하는 일이 대부분인 도구입니다.
→ **파일 → 최근 파일** 목록(U-14 설정에 같이 저장)과, 창에 끌어다 놓기: `.bms` → 열기 · 폴더 → 폴더 열기 · `.ogg` → 음원 · `.wav` → 키음 추가.

### U-16. 키음 음량을 못 줄이고, 정지해도 울린다

키음은 🔊/🔇 뿐입니다. 배경음과 섞였을 때 키음이 너무 크거나 작아도 조절할 수 없습니다.
또 정지해도 [`KeySoundPlayer.StopAll`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) 을 부르지 않아 **이미 울리는 키음은 끝까지** 나옵니다(테스트에서만 부름).
→ 오른쪽 패널에 키음 음량 슬라이더(믹서에서 곱하기 한 번), `StopPlayback` 에서 `StopAll()`.

### U-17. 세로 줌이 두 배 폭뿐이다

세로 줌 슬라이더가 **10~16** 입니다(노트 그림을 크게 보려고 4~8에서 옮겼습니다). 곡 전체 흐름을 한 화면에 보거나, 192분할을 크게 펼쳐 보기 어렵습니다. `Ctrl+휠` 줌도 없습니다.
→ 범위를 넓히고(예: 1~32), 격자 위 `Ctrl+휠` 로 마우스 자리를 중심으로 줌.

### U-18. 자잘한 것

| 무엇 | 어디 | 고칠 방향 |
|:---|:---|:---|
| 오른쪽 패널 **[키음 추가]** 는 한 번에 하나 · `.wav` 만 고를 수 있음 (🎨 팔레트는 여러 개 · OGG 키음은 재생은 됨) | [`MainWindow.OnAddWavClick`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) | `AllowMultiple = true`, 필터에 `*.ogg` |
| ✅ ~~📊 통계·🎛️ 컨트롤 패널은 `Esc` 로 안 닫힘~~ (`10d0e0e` 에서 두 창에 `OnKeyDown` 추가) | `NoteStatsWindow` · `ControlPanelWindow` | — |
| 같은 칸을 **같은 키음으로** 다시 찍어도 되돌리기 칸이 쌓이고 `*` 가 붙음 | [`PlaceNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) | 키음이 같으면 소리만 내고 기록하지 않음 |
| 🧰 검색 창 마디 범위가 `0~999` — 파서는 네 자리 마디도 읽음 | [`NoteSearchWindow.axaml`](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml) | 최댓값을 `MeasureCount` 에 맞춤 |
| 키음 버튼이 **꺼진 상태에서 "🔇 키음 소리 끄기"** 라고 보여서, 켜져 있는지 꺼져 있는지 헷갈림 | [`KeySoundToggleText`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs) | 상태를 적기: "🔊 키음 켜짐" / "🔇 키음 꺼짐" |

---

## 📌 이미 다른 문서에 있는 것

아래는 이미 적혀 있어서 여기서는 번호만 잇습니다.

| 무엇 | 어디 |
|:---|:---|
| 하트·장애물·고스트를 격자에서 구별해 그리기 | [authoring_time.md A-2](authoring_time.md) · [note_circle_icon.md](../plans/note_circle_icon.md) |
| 드래그로 홀드 시작~끝 한 번에 찍기 | [authoring_time.md A-3](authoring_time.md) |
| 클립보드(`Ctrl+C/X/V`) · 미러 · 레인 회전 | [authoring_time.md B-2](authoring_time.md) |
| A-B 구간 반복 재생 | [authoring_time.md B-3](authoring_time.md) |
| 마우스로 노트 끌어 옮기기 | [authoring_time.md B-4](authoring_time.md) |
| 키보드 입력 · 실시간 녹음 | [authoring_time.md B-5](authoring_time.md) |
| 같은 마디·채널 두 줄 → 저장 때 노트 소실 | [muse_dash_specialization.md §2-2](../plans/muse_dash_specialization.md#2-2--이-계획을-세우다-발견한-버그-홀드와-무관) |
| 비디오가 패널 밖으로 삐져나옴 | [known_issues.md 25-2](known_issues.md#-25-2-비디오가-scrollviewer-밖으로-삐져나온다) |

---

## 🔧 부록 — 쓰는 사람에게 직접 보이지 않는 것

같은 점검에서 나온 코드 쪽 발견입니다. 당장 불편을 만들지는 않지만, 다음 기능을 얹을 때 발목을 잡을 자리입니다.

| 무엇 | 어디 | 왜 신경 쓰나 |
|:---|:---|:---|
| ✅ (`b253759`) 재생 중 **격자 전체를 초당 30번** 다시 그림 (커서가 격자와 같은 컨트롤) | [`TimelineControlBase`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) `AffectsRender` 의 `PlaybackPositionSeconds` | 되돌렸던 뷰포트 컬링(→ [known_issues D](known_issues.md#-d-뷰포트-컬링)) 대신 **커서만 얇은 겹 컨트롤로 떼면** 렌더 결과를 흔들지 않고 부담이 사라집니다 |
| ✅ HEADER 동기화 — `PullHeaderFromChart` / `CopyHeaderTo` 가 TITLE·ARTIST·GENRE·LEVEL·BPM·PLAYER·RANK·AudioOffsetMs 를 일관되게 왕복 (`BmsWriter.Write` 는 인자 7개 유지) | [`MainWindowViewModel.FileIO.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) · [`BmsWriter.cs`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) | `v0.2.x` 기준 되돌리기/저장 불일치 해소 |
| 되돌리기가 **이름 문자열**(`"건반 BMS 가져오기"`)을 비교해 문서 전체 복원 여부를 정함. 문서 전체 복사본을 편집마다 뜸 | [`MainWindowViewModel.History.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs) | 이름을 바꾸면 조용히 깨집니다. 스냅샷에 "문서 복원" 플래그를 두면 둘 다 풀립니다 |
| ✅ (`b253759`) 마디 복사를 되돌리면 원래 고른 노트가 아니라 **빈 선택**이 돌아옴 | [`CopyNotesByMeasureOffset`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) — 선택을 기록보다 먼저 바꿈 | 두 줄 순서만 바꾸면 됩니다 |
| 테스트 패키지가 오래됨 (`Microsoft.NET.Test.Sdk` 17.3.3 · `xunit` 2.4.2). (이후 v0.2.x 에서 WAV 디코더·복구·렌더링·감사 테스트는 대폭 확충되어 현재 554개 통과, 마디 복사 UI E2E 등 일부만 남음) | [테스트 csproj](../../muse%20dash%20bms%20editer.Tests/muse%20dash%20bms%20editer.Tests.csproj) | |
| 낡은 글 — plans 문서의 옛 언급 *(옛 `win-x64.pubxml` 은 v0.2.3 에서 삭제되었고, 코드 주석이 가리키던 없는 문서 `hold_pairing_spec.md` · `game_profiles.md` 도 v0.2.4 에서 실제 문서 링크로 수정됨)* | [personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml) · [muse_dash_specialization.md §7](../plans/muse_dash_specialization.md) | |

---

## 🗺️ 권장 순서

1. **🛡️ S-3 · S-1 · S-2 를 한 덩어리로** — 자동 저장 폴더를 만들고, 예외 처리기가 그 함수로 비상 저장하고, 로그도 거기에 씁니다. 하루~이틀. **이것 하나가 4시간짜리 작업을 지킵니다.**
2. **🛡️ S-8 · S-5** — 둘 다 작고, "조용히 사라지는" 경우를 막습니다. S-8 은 문서가 텍스트 편집기를 권하는 한 반드시 필요합니다.
3. **🛡️ S-7 · S-4** — S-1 을 넣었다면 S-7 을 바로 뒤에(거짓 비상 저장 방지).
4. **U-1 · U-2 · U-3** 을 한 번에 — 셋 다 "키가 엉뚱한 데로 간다"이고 [`MainWindow.axaml.cs`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) 한 파일입니다. 헤드리스 테스트로 막기도 쉽습니다.
5. **U-4 · U-5 · U-7 · U-16** — 재생 쪽. 역시 작고, 매일 걸립니다.
6. **U-6 · U-13 · U-9** — 열기와 키음 파일 쪽.
7. **U-8 · U-10 · U-11** — 이미 있는 코드를 잇거나 키를 다는 일이라 효과 대비 가장 쌉니다.
