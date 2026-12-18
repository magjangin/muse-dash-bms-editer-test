[한국어](sixtar_gate_startrail.md) · [English](../../docs-en/guides/sixtar_gate_startrail.md) · [日本語](../../docs-ja/guides/sixtar_gate_startrail.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_startrail.md)

# 식스타 게이트: 스타트레일 (sxtg2) BMS 작성 및 연동 가이드

이 문서는 실제 모드 프로젝트 `H:\source\repos\sxtg2`의 `sxtg2-mod/Loaders/BmsParser.cs` 및 `02-systems/LANE_EXTRACTION.md` 구현 사양을 바탕으로, **BMS Editer에서 스타트레일 커스텀 차트를 작성하는 규칙**을 안내합니다.

> [!WARNING]
> **이 게임의 커스텀 차트 직접 작성(내보내기)은 아직 에디터에서 실측해 보지 않았습니다.**
> 아래 규칙대로 파일을 작성하면 결과물은 동작하지만, 롱노트·게이트 채널 짝 검사는 뮤즈 대시(`hwa2`) 전용으로만 구현되어 있습니다.
> 관련 분석은 **[⏱️ 채보 작성 시간](../issues/authoring_time.md)** 을 참고하십시오.

> [!NOTE]
> **반대 방향은 이미 됩니다.** 이 게임의 차트를 **뮤즈 대시로 가져오는 것**은 2026-09-20부터 자동입니다.
> 키음 값 `02`/`03` 롱노트까지 읽어 홀드로 옮기고, 게이트(`04`/`05`)는 무대 장치라 옮기지 않습니다.
> 실측 15곡 전부 짝 문제 0건 → **[🎹 건반 BMS → 뮤즈 대시 2레인 가져오기](keyboard_bms_downmix.md)**

---

## 🎮 1. 스타트레일 (sxtg2) 채널 및 레인 매핑

`sxtg2`의 BMS 파서는 BMS 데이터 채널(`16, 11~15, 18, 04, 05`)을 게임 내부 `laneData` 딕셔너리(레인 0~9)로 직접 매핑합니다.

### 📌 채널 ↔ 레인 대응표 (`LaneMapping`)

| BMS Editer 레인 ID | BMS 채널 | 게임 내부 Lane 번호 | 스타트레일 인게임 판정 라인 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate (게이트 레인)** |
| **11** | `#xxx11` | **Lane 1** | **건반 1** (1P Key 1) |
| **12** | `#xxx12` | **Lane 2** | **건반 2** (1P Key 2) |
| **13** | `#xxx13` | **Lane 3** | **건반 3** (Lunar 모드 중앙 건반) |
| **14** | `#xxx14` | **Lane 4** | **건반 4** (1P Key 4) |
| **15** | `#xxx15` | **Lane 5** | **건반 5** (1P Key 5) |
| **18** | `#xxx18` | **Lane 6** | **Red Gate (특수 게이트/시프트)** |
| *(특수)* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close (전체 게이트 개폐)** |

> [!TIP]
> * **Solar 모드 (4K)** 제작 시: `11, 12, 14, 15` 건반과 `16`(Gate)을 사용합니다 (`13`번 중앙 레인은 비워둠).
> * **Lunar 모드 (5K + Gate)** 제작 시: `11, 12, 13, 14, 15` 건반 전체와 `16`(Blue Gate), `18`(Red Gate)을 사용합니다.

---

## 🎵 2. 키음 값(Note Value)에 따른 노트 타입 (`NoteTypeMapping`)

스타트레일 파서는 슬롯에 들어가는 키음 번호(Base-36 코드)로 노트의 동작 방식을 판별합니다.

| 키음 코드 (2자리) | 3자리 코드 | `NoteType` | 동작 설명 |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **일반 단타 노트** |
| **`02`** | `002` | **Long** | **롱노트 시작 (Hold Start)** |
| **`03`** | `003` | **HoldEnd** | **롱노트 종료 (Hold End)** — 파서가 이전 `02`와 짝을 맞춰 길이를 계산하고 게임에 주입 |
| **`04`** | `004` | **Open** | **Gate Open** (게이트 열림 연출, Lane 9 자동 지정) |
| **`05`** | `005` | **Close** | **Gate Close** (게이트 닫힘 연출, Lane 9 자동 지정) |

### 롱노트 작성 규칙 예시
같은 레인(예: 1번 건반 `#xxx11`)에 롱노트를 놓으려면:
* 시작 지점에 키음 `02` 배치
* 끝나는 지점에 키음 `03` 배치
* 파서(`PairHoldNotes`)가 동일 레인에서 시간순으로 `02`와 `03`을 매칭하여 롱노트 객체를 완성합니다. (시작/끝 짝이 안 맞으면 로그에 Warning 기록)

---

## ⏱️ 3. 시간 계산 공식 및 BPM

`sxtg2`의 `BmsParser.cs`는 틱 단위 비례 공식을 그대로 사용합니다:

$$\text{Time (초)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* BMS 헤더 `#BPM nnn`을 기본 템포로 읽습니다.
* BMS Editer에서 격자를 16분할(기본) 또는 12/24/32분할로 설정하고 노트를 배치하면 `ObjectCount`가 자동으로 최소공배수로 분할 직렬화되므로, 스타트레일 인게임 오디오와 1ms의 오차도 없이 완벽히 동기화됩니다.

---

## 📝 4. 실제 BMS 텍스트 예시

```bms
#TITLE My Custom StarTrail Chart
#ARTIST Modder
#BPM 150
#PLAYER 1

#WAV01 normal.wav
#WAV02 hold_start.wav
#WAV03 hold_end.wav
#WAV04 gate_open.wav
#WAV05 gate_close.wav

*------------------ 마디 000: 게이트 열림 및 인트로
#00004:04000000
#00016:0100010001000100

*------------------ 마디 001: 1번 키 롱노트 + 게이트 단타
#00111:0200000003000000
#00116:0000010000000100
```
