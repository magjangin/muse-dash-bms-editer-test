# Muse Dash BMS Editor (AGENTS.md)

*Muse Dash* (Unity 2021+ Il2Cpp, MelonLoader 모드 연동)용 `.bms` 차트(지상 `13`/공중 `14` 2채널)를 편집·다운믹스하는 독립 데스크톱 앱입니다.
.NET 10.0, Avalonia UI 12.2.2, SkiaSharp(Windows x64) 기반이며 **현재 버전**: v0.2.40 (2026-12-31 `dotnet test -c Release` 테스트 771개 전부 통과, 빌드 경고 0개)입니다.

## 핵심 불변 규칙 (Always-On Invariants)

1. **1번 개인용 vs 2번 릴리즈용 패키징 분리**: `1`번(`muse dash 1 bms editer 1.exe`, 골드 아이콘)은 `EmbedNoteIcons=true` 단일 파일(외부 `note_icons/` 금지, Git 제외), `2`번(`muse dash 1 bms editer 2.exe`, 블루 아이콘)은 `EmbedNoteIcons=false` + 외부 `note_icons/` 동반 구성입니다.
2. **클린 빌드 및 임의 리네임 금지**: `.NET Single-File` 캐시 꼬임 방지를 위해 배포 전 대상 폴더 기존 산출물을 반드시 삭제하고, `Move-Item` 등 사후 리네임 시 `HostFXR 0x80008092` 크래시가 나므로 프로필 `<AssemblyName>`을 유지합니다.
3. **SDK 고정 & 무음 테스트 정책**: 루트 [`global.json`](global.json)(.NET 10 SDK `10.0.100`, 프리뷰 금지)을 고정하며, 테스트·에이전트 실행(`SilentTestRun`, `ANTIGRAVITY_AGENT` 등)은 `AudioOutput.Muted`로 자동 무음 처리됩니다(`BMSEDITER_MUTE=1/0`, `BMSEDITER_TEST_SOUND=1`).
4. **UID 규칙 & 원본 보존**: 에셋 파일명 앞 6자리 `zzxxyy`(`0002` 하트·`0003` 음표·`0004` 씬전환 우선), 타임라인 `time = tick * 240 / bpm`, 원본 인코딩·줄바꿈·`#IF` 갈래 헤더/상대 경로 보존 및 `#BASE 62` 소문자 키 차단을 유지합니다.
5. **CI 없음 & 로컬 일치 검증**: GitHub Actions 미사용 — 릴리즈 전 로컬 `dotnet test -c Release`가 유일한 관문입니다. 버전·테스트 수·문서 변경 시 `.csproj`, [`README.md`](README.md), `AGENTS.md`, [`known_issues.md`](docs/issues/known_issues.md), [`code_explanation.md`](docs/architecture/code_explanation.md)를 함께 갱신해 `RepositoryConsistencyTests`를 통과시켜야 합니다.
6. **점검 요청 범위**: "문서/코드를 봐 달라"는 요청 시 문서만 코드에 맞추고, 발견한 버그는 `docs/issues/`에 기록만 한 뒤 코드 수정 전 먼저 확인받습니다.

## 빌드 · 테스트 · 실행

* **테스트**: `dotnet test -c Release` (단위·헤드리스·일관성 테스트 714개; 푸즈 심화는 `BMS_FUZZ_ROUNDS=300000`)
* **1번 개인용 빌드**: [`build_personal.bat`](build_personal.bat) → `publish/personal/muse dash 1 bms editer 1.exe`
* **2번 릴리즈용 빌드**: [`build_release.bat`](build_release.bat) → `publish/release/muse dash 1 bms editer 2.exe` + `note_icons/`
* **전체 클린 패키징**: [`build_publish.bat`](build_publish.bat) (2번 릴리즈용 → 1번 개인용 순 클린 빌드)
* **개인용 즉시 실행**: [`run_personal.bat`](run_personal.bat) (없으면 자동 빌드 후 실행)
* **보조 CLI 도구**: `tools/` (Python 오가닉 다운믹스 · 1:1 원형 커버 변환)

## 상세 문서 라우팅 (docs/handover/)

> 아래 문서는 매 세션 자동 로드되지 않으므로 해당 작업 전 직접 읽으세요.

| 문서 | 내용 | 언제 읽는가 |
|---|---|---|
| [packaging-and-build.md](docs/handover/packaging-and-build.md) | 1·2·3대 패키징 규칙, 빌드 스크립트, SDK 고정·프로필 | 배포·빌드·프로필·아이콘 수정 전 |
| [architecture-and-assets.md](docs/handover/architecture-and-assets.md) | 대상 게임 사양, 폴더 구조, UID `zzxxyy` 규칙·탐색 순서 | 아키텍처 파악 및 노트 에셋·파서 작업 전 |
| [verification-and-workflow.md](docs/handover/verification-and-workflow.md) | 검증 현황, 문서 체크리스트, 무음 스위치, CI·점검 규칙 | 테스트·문서 동기화·점검 작업 전 |
| [rationale.md](docs/handover/rationale.md) | 핵심 설계 의도 & Rationale (v0.1.8~v0.2.30) | 우회·구현 이유 확인 및 기존 동작 변경 전 |
| [dead-ends.md](docs/handover/dead-ends.md) | 시도했다가 실패한 것들 (Dead Ends / 주의사항) | 새 접근 시도 및 코드 수정 전 (**필독**) |
| [intuitive-ux-plan.md](docs/handover/intuitive-ux-plan.md) | 직관적인 개선 계획 (툴바 압축·보조 창 통폐합·컨텍스트 바·구간반복·역할 경계) | UI/UX 정리·구조 개선 작업 착수 전 |
| [docs/README.md](docs/README.md) | 저장소 전체 문서 목차 (가이드·사양·이슈·계획서) | 기능별 상세 가이드·이슈 문서를 찾을 때 |
| [code_explanation.md](docs/architecture/code_explanation.md) | 서비스·뷰모델·테스트 묶음 구조 표 | 새 서비스·뷰모델·테스트 추가 시 |
| [known_issues.md](docs/issues/known_issues.md) | 알려진 이슈 및 버전·테스트 수 머리말 | 버전·테스트 수 갱신 및 버그 기록 시 |

## 화면 모양 (2026-12-23)

- `Styles/Hwa.axaml`은 도구 31곳이 함께 쓰는 공통 모양이다(버튼·탭 크기, 카드, 순서 번호, 빈 목록 안내). **이 저장소에서만 고치지 말 것.** 이 도구에만 필요한 모양은 `App.axaml`이나 화면 파일에 둔다. 강조색과 바탕색은 `App.axaml`의 `FluentTheme.Palettes`에 있다.
- 빈 목록에는 다음에 할 일을 적는다(`StackPanel Classes="empty"`). 목록 항목 수 바인딩은 `IsVisible="{Binding !#목록이름.ItemCount}"`.
- 화면 확인은 Avalonia.Headless로 실제 앱을 창 없이 띄워 그림으로 뽑아서 했다(어두운 테마). 마우스로 직접 눌러 보는 실기는 하지 않았다.
- **UI 재진입·종료 레이스 가드 (2026-12-31):** `OnReloadOggClick`·`OnAddWavClick`·`OnImportKeysoundsClick`에 `_isFileDialogOpen` 및 `_isClosed` 가드를, `WavPaletteWindow.OnAddWavClick`에 `_isAddingWav` 가드를 추가했습니다.
