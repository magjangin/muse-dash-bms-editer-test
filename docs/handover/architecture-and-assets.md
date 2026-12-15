# muse dash bms editer — 아키텍처, 대상 게임 사양 & 에셋 파이프라인

> `AGENTS.md`에서 2026-12-15에 분리한 원문입니다 (내용 무손실, 상대 링크만 `../../` 기준으로 보정). 허브: [AGENTS.md](../../AGENTS.md)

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
muse dash bms editer.Tests/     # xUnit + Avalonia Headless 테스트 (원문 작성 시점 657개, 현재 670개)
tools/                          # Python 오가닉 다운믹스·1:1 원형 커버 CLI 유틸리티
docs/                           # 설계 원리, 게임별 가이드, 사양, 계획서, 이슈 기록
```

---

## 3. 커스텀 에셋 주입 파이프라인 & UID 규칙

* **UID 규칙**: 파일명 앞 6자리 `zzxxyy`
  - **앞 4자리(`zzxx`) 공통 특수 접두사 우선**: `0002`=하트, `0003`=음표, `0004`=씬전환(`yy`가 목표 씬 번호)
  - **`zz` (일반 씬)**: 씬 번호 (`01`~`12`)
  - **`xx` (일반 씬 노트 종류)**: `01`=보스 연출, `02`=홀드(롱노트), `03`/`09`=장애물(톱니), `04`=샌드백, `05`=복선/톱니, `10`=일반 노트, `15`=해머, `17`=고스트(유령) 등
  - **`yy`**: 모션 및 방향/속도 (`01`~`03` 지상 속도 1~3, `04`~`06` 공중 속도 1~3)
* **탐색 우선순위 ([`NoteIcons.cs`](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs))**:
  1. 사용자 폴더 (`%LOCALAPPDATA%\muse dash bms editer\note_icons`)
  2. exe 인접 `note_icons/` 폴더 (`AppContext.BaseDirectory/note_icons`)
  3. 현재 작업 디렉터리 (`Directory.GetCurrentDirectory()/note_icons`)
  4. 상위 디렉터리 개발 경로 폴백 (`muse dash bms editer/note_icons`)
  5. 어셈블리 내장 리소스 (`note_icons/{uid}.png`, `EmbedNoteIcons=true` 시)
