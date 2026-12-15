# muse dash bms editer — 검증 현황, 테스트 환경 & 문서 점검 워크플로

> `AGENTS.md`에서 2026-12-15에 분리한 원문입니다 (내용 무손실, 상대 링크만 `../../` 기준으로 보정). 허브: [AGENTS.md](../../AGENTS.md)

## 검증 현황 & 문서 점검 체크리스트

* **현재 버전**: v0.2.30 (`.csproj` 의 `Version`). **테스트 677개 전부 통과** (2026-12-15, Avalonia 12.2.1, `dotnet test -c Release`). 빌드 경고 0개.
  v0.2.6(`32150e2`)에서 0306 배율을 넣다가 `ScaleByKind["0112"]`(38/30)가 같이 지워져 `NoteIconTests.가로로_넓은_0112와_꼬리_달린_0106만_키운다`가 계속 실패했었다. 2026-12-10에 복구했다(포크 `muse dash 2 bms editer`와 [`docs/plans/note_circle_icon.md`](../plans/note_circle_icon.md)에는 남아 있었다).
  일부 "실제 차트" 테스트는 개발 PC 의 게임 폴더를 읽고, 없으면 통과로 끝납니다.
* **문서를 고칠 때 같이 볼 곳**: 새 서비스/뷰모델을 추가하면 [`docs/architecture/code_explanation.md`](../architecture/code_explanation.md) 의 표와 테스트 묶음 표,
  버전·테스트 수가 바뀌면 [`docs/issues/known_issues.md`](../issues/known_issues.md) 머리말과 이 절 (및 `AGENTS.md`)을 함께 갱신하십시오 (이전에 224개로 굳어 있던 적이 있습니다).
  어긋나면 [`RepositoryConsistencyTests`](../../muse%20dash%20bms%20editer.Tests/RepositoryConsistencyTests.cs) 가 떨어집니다(버전 표기 · SDK 고정 · Avalonia 패키지 버전 · 배포 프로필 · 문서 링크).
* **테스트·에이전트 실행은 무음, 사람은 소리 출력**: `SilentTestRun` 이 테스트 중 `AudioOutput.Muted` 를 켜고, 앱 직접 실행 시에는 에이전트/CI 환경 변수(`ANTIGRAVITY_AGENT`, `CLAUDECODE`, `CODEX_THREAD_ID`, `CI` 등)가 있으면 자동 무음, 사람이 직접 실행하면 소리가 정상 출력됩니다. 강제 제어는 `BMSEDITER_MUTE=1`/`0`, 테스트 소리 확인은 `BMSEDITER_TEST_SOUND=1`. 소리를 내는 출력 경로를 새로 만들면 이 스위치를 꼭 보게 하십시오.
* **SDK 고정**: 루트 [`global.json`](../../global.json) 이 .NET 10 SDK 대역(`10.0.100`, `latestFeature`, 프리뷰 금지)을 고정합니다. 다른 메이저나 프리뷰가 깔려도 빌드가 넘어가지 않습니다.
* **CI 없음**: GitHub Actions 빌드·테스트는 2026-12-05 에 채택하지 않기로 했습니다(PR 19 의 닫는 글). 릴리즈 전 로컬 `dotnet test -c Release` 가 유일한 관문입니다. 의존성 PR(`.github/dependabot.yml`, Avalonia 만)도 로컬에서 테스트한 뒤 합칩니다.
* **점검 요청의 범위**: "문서/코드를 봐 달라"는 요청은 문서를 코드에 맞추는 일입니다. 찾은 버그는 `docs/issues/` 에 적기만 하고, 코드 수정은 먼저 확인받으십시오.
