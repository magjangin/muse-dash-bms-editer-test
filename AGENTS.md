# Muse Dash BMS Editor — Project Handover & Agent Guide

> [!CAUTION]
> ## 🚨 [필수 인수인계 원칙] 가장 중요한 1, 2, 3대 패키징 규칙
> 본 프로젝트의 유지보수 및 추가 개발 시 **아래 1, 2, 3번 규칙은 어떠한 경우에도 반드시 준수**해야 합니다:
>
> 1. **1번: 개인용 바이너리 (`publish/personal/muse dash 1 bms editer 1.exe`)**:
>    - **에셋 100% 영구 내장 단일 파일**: `EmbedNoteIcons=true` 옵션으로 빌드되어 모든 게임 스프라이트(120여 개 PNG)가 exe 내부에 완전히 임베드된 **순수 단일 실행 파일**입니다.
>    - **외부 폴더 절대 금지**: `publish/personal/` 디렉터리에는 외부 `note_icons/` 폴더를 복사하지 않고 오직 `muse dash 1 bms editer 1.exe` 단 하나만 존재해야 합니다.
>    - **시각적 식별**: 앱/창 아이콘은 **골드 앰버 + 숫자 1 뱃지**(`Assets/icon_personal.ico`), 창 제목 끝에 `(1. 개인용)` 이 자동 표기됩니다.
>    - **보안 및 저작권**: 게임 저작권 에셋이 내장되어 있으므로 **Git 추적에서 100% 영구 제외**(`.gitignore`)되어 있습니다.
>
> 2. **2번: 릴리즈용 바이너리 (`publish/release/muse dash 1 bms editer 2.exe`)**:
>    - **외부 폴더 분리형 패키지**: exe 자체는 에셋이 미내장된 순수 바이너리(`EmbedNoteIcons=false`)이며, **외부 `note_icons/` 폴더가 반드시 함께 있는 구성**입니다.
>    - **시각적 식별**: 앱/창 아이콘은 **사이언 블루 + 숫자 2 뱃지**(`Assets/icon_release.ico`), 창 제목 끝에 `(2. 릴리즈용)` 이 자동 표기됩니다.
>    - **용도**: 공개 깃허브 Releases 배포용 또는 외부 에셋 폴더를 직접 관리하는 사용자 대상 패키지입니다.
>
> 3. **3번: 퍼블리싱 전 클린 빌드 및 어셈블리명 고정 필수**:
>    - **사전 삭제 필수**: `.NET Single-File` 환경 특성상 기존 산출물이 남아있는 상태에서 덮어쓰기 빌드를 진행하면 캐시 꼬임 및 매니페스트 불일치가 발생합니다. 퍼블리싱 전 **반드시 대상 폴더의 기존 산출물을 완전 삭제 후 새로 패키징**해야 합니다 (`build_publish.bat`, `build_personal.bat`, `build_release.bat`에 기본 탑재).
>    - **임의 리네임 금지**: 빌드 후 파일 시스템에서 exe 이름을 임의 변경(`Move-Item`)하면 `HostFXR 0x80008092` 크래시가 발생하므로, 반드시 프로필의 `<AssemblyName>`(`muse dash 1 bms editer 1`, `muse dash 1 bms editer 2`)을 통해 컴파일 시점부터 파일명이 결정되도록 유지해야 합니다.

---

## 1. 대상 게임 사양 및 환경 고정

* **대상 게임**: *Muse Dash* (Steam PC / Mobile 포맷 호환)
* **Unity 버전 & 런타임 백엔드**: Unity 2021+ 기반, **Il2Cpp 백엔드**
* **차트 포맷**: `.bms` (BMS 2채널 지상 `13` / 공중 `14` 변형 포맷)
* **런타임 아키텍처**: 
  - 에디터 본체: .NET 10.0, Avalonia UI 12.2.1, SkiaSharp 기반 독립 데스크톱 애플리케이션 (Windows x64)
  - 인게임 연동: BMS 차트 및 BGM/BGA 주입 방식 (MelonLoader 모드 기반 로딩 대상)

---

## 2. 프로젝트 및 아키텍처 구조

```
muse dash bms editer/
├── Assets/                     # 앱 아이콘 (icon_personal.ico, icon_release.ico 등)
├── Models/                     # BMS 차트 데이터 모델 (BmsChart, BmsNote, BmsHeader, HoldModels 등)
├── Profiles/                   # 게임별 홀드 짝/다운믹스 규칙 JSON (EmbeddedResource)
├── Services/                   # 핵심 도메인 로직
│   ├── BmsParser.cs / BmsWriter.cs  # 원본 보존형 BMS 파서/라이터 (인코딩 자동 보존)
│   ├── ChartTimeline.cs        # 타임라인 계산 (time = tick * 240 / bpm)
│   ├── NoteIcons.cs / NoteIconImage.cs  # UID(6자리) 기반 스프라이트 다듬기·탐색
│   ├── NoteIconImporter.cs     # Spine Support Tool 렌더링 에셋 가져오기
│   ├── Downmix/                # 건반 BMS -> 뮤즈 대시 2레인 자동 변환 엔진
│   └── Holds/                  # 홀드/샌드백 짝 검사 및 자동 연결
├── ViewModels/                 # MVVM ViewModel 계층 (CommunityToolkit.Mvvm)
├── Views/                      # Avalonia 뷰 및 커스텀 렌더 컨트롤 (NoteGridControl 등)
├── note_icons/                 # (로컬 전용) 게임 추출 스프라이트 에셋 (Git 제외)
└── Properties/PublishProfiles/ # 배포 프로필 (personal.pubxml, release.pubxml)
muse dash bms editer.Tests/     # xUnit + Avalonia Headless 테스트 (657개)
tools/                          # Python 오가닉 다운믹스·1:1 원형 커버 CLI 유틸리티
docs/                           # 설계 원리, 게임별 가이드, 사양, 계획서, 이슈 기록
```

---

## 3. 핵심 설계 의도 & Rationale (우회 및 구현 이유)

> 원문 전체는 [docs/handover/rationale.md](docs/handover/rationale.md)로 옮겼습니다 (2026-12-01, 무손실 분리).

---

## 4. 커스텀 에셋 주입 파이프라인 & UID 규칙

* **UID 규칙**: 파일명 앞 6자리 `zzxxyy`
  - **앞 4자리(`zzxx`) 공통 특수 접두사 우선**: `0002`=하트, `0003`=음표, `0004`=씬전환(`yy`가 목표 씬 번호)
  - **`zz` (일반 씬)**: 씬 번호 (`01`~`12`)
  - **`xx` (일반 씬 노트 종류)**: `01`=보스 연출, `02`=홀드(롱노트), `03`/`09`=장애물(톱니), `04`=샌드백, `05`=복선/톱니, `10`=일반 노트, `15`=해머, `17`=고스트(유령) 등
  - **`yy`**: 모션 및 방향/속도 (`01`~`03` 지상 속도 1~3, `04`~`06` 공중 속도 1~3)
* **탐색 우선순위 ([`NoteIcons.cs`](muse%20dash%20bms%20editer/Services/NoteIcons.cs))**:
  1. 사용자 폴더 (`%LOCALAPPDATA%\muse dash bms editer\note_icons`)
  2. exe 인접 `note_icons/` 폴더 (`AppContext.BaseDirectory/note_icons`)
  3. 현재 작업 디렉터리 (`Directory.GetCurrentDirectory()/note_icons`)
  4. 상위 디렉터리 개발 경로 폴백 (`muse dash bms editer/note_icons`)
  5. 어셈블리 내장 리소스 (`note_icons/{uid}.png`, `EmbedNoteIcons=true` 시)

---

## 5. 시도했다가 실패한 것들 (Dead Ends / 주의사항)

> 원문 전체는 [docs/handover/dead-ends.md](docs/handover/dead-ends.md)로 옮겼습니다 (2026-12-01, 무손실 분리).

---

## 6. 빌드 & 패키징 스크립트 가이드

| 스크립트 | 대상 파일 | 설명 |
| :--- | :--- | :--- |
| **[`build_personal.bat`](build_personal.bat)** | `publish/personal/muse dash 1 bms editer 1.exe` | **[1번: 개인용]** 골드 아이콘 + 에셋 100% 내장 단일 exe 패키징 |
| **[`build_release.bat`](build_release.bat)** | `publish/release/muse dash 1 bms editer 2.exe` | **[2번: 릴리즈용]** 블루 아이콘 + 외부 `note_icons` 폴더 세트 패키징 |
| **[`build_publish.bat`](build_publish.bat)** | 둘 다 | 기존 산출물 삭제 후 **2번(릴리즈용) → 1번(개인용)** 순서로 클린 패키징 |
| **[`run_personal.bat`](run_personal.bat)** | 실행 | 1번 개인용 exe를 바로 실행 (없으면 자동 빌드 후 실행) |

---

## 7. 검증 현황 & 문서 점검 체크리스트

* **현재 버전**: v0.2.30 (`.csproj` 의 `Version`). **테스트 666개 전부 통과** (2026-12-12, Avalonia 12.2.1, `dotnet test -c Release`). 빌드 경고 0개.
  v0.2.6(`32150e2`)에서 0306 배율을 넣다가 `ScaleByKind["0112"]`(38/30)가 같이 지워져 `NoteIconTests.가로로_넓은_0112와_꼬리_달린_0106만_키운다`가 계속 실패했었다. 2026-12-10에 복구했다(포크 `muse dash 2 bms editer`와 `docs/plans/note_circle_icon.md`에는 남아 있었다).
  일부 "실제 차트" 테스트는 개발 PC 의 게임 폴더를 읽고, 없으면 통과로 끝납니다.
* **문서를 고칠 때 같이 볼 곳**: 새 서비스/뷰모델을 추가하면 [`docs/architecture/code_explanation.md`](docs/architecture/code_explanation.md) 의 표와 테스트 묶음 표,
  버전·테스트 수가 바뀌면 `docs/issues/known_issues.md` 머리말과 이 절을 함께 갱신하십시오 (이전에 224개로 굳어 있던 적이 있습니다).
  어긋나면 `RepositoryConsistencyTests` 가 떨어집니다(버전 표기 · SDK 고정 · Avalonia 패키지 버전 · 배포 프로필 · 문서 링크).
* **테스트·에이전트 실행은 무음, 사람은 소리 출력**: `SilentTestRun` 이 테스트 중 `AudioOutput.Muted` 를 켜고, 앱 직접 실행 시에는 에이전트/CI 환경 변수(`ANTIGRAVITY_AGENT`, `CLAUDECODE`, `CODEX_THREAD_ID`, `CI` 등)가 있으면 자동 무음, 사람이 직접 실행하면 소리가 정상 출력됩니다. 강제 제어는 `BMSEDITER_MUTE=1`/`0`, 테스트 소리 확인은 `BMSEDITER_TEST_SOUND=1`. 소리를 내는 출력 경로를 새로 만들면 이 스위치를 꼭 보게 하십시오.
* **SDK 고정**: 루트 `global.json` 이 .NET 10 SDK 대역(`10.0.100`, `latestFeature`, 프리뷰 금지)을 고정합니다. 다른 메이저나 프리뷰가 깔려도 빌드가 넘어가지 않습니다.
* **CI 없음**: GitHub Actions 빌드·테스트는 2026-12-05 에 채택하지 않기로 했습니다(PR 19 의 닫는 글). 릴리즈 전 로컬 `dotnet test -c Release` 가 유일한 관문입니다. 의존성 PR(`.github/dependabot.yml`, Avalonia 만)도 로컬에서 테스트한 뒤 합칩니다.
* **점검 요청의 범위**: "문서/코드를 봐 달라"는 요청은 문서를 코드에 맞추는 일입니다. 찾은 버그는 `docs/issues/` 에 적기만 하고, 코드 수정은 먼저 확인받으십시오.

---

## 주제별 상세 문서 (`docs/handover/`)

> 아래 문서는 매 세션 자동 로드되지 않습니다. 해당 작업을 하기 전에 직접 읽으세요.

| 문서 | 내용 | 언제 읽는가 |
|---|---|---|
| [rationale.md](docs/handover/rationale.md) | 핵심 설계 의도 & Rationale | 우회·구현 방식의 이유를 알아야 할 때, 기존 동작을 바꾸기 전 |
| [dead-ends.md](docs/handover/dead-ends.md) | 시도했다가 실패한 것들 (Dead Ends) | 새 접근을 시도하기 전 (중복 삽질 방지) — **수정 전 반드시 확인** |
