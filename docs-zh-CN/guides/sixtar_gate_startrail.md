[한국어](../../docs/guides/sixtar_gate_startrail.md) · [English](../../docs-en/guides/sixtar_gate_startrail.md) · [日本語](../../docs-ja/guides/sixtar_gate_startrail.md) · [简体中文](sixtar_gate_startrail.md)

> 本文档为韩语原版的翻译。

# Sixtar Gate: STARTRAIL (`sxtg2`) BMS 编写与对接指南

本文档基于实际模组项目 `H:\source\repos\sxtg2` 中的 `sxtg2-mod/Loaders/BmsParser.cs` 与 `02-systems/LANE_EXTRACTION.md` 实现规范，介绍**在 BMS Editer 中编写 STARTRAIL 自制谱面的规则**。

> [!WARNING]
> **本游戏的自制谱面直接编写（导出）尚未在编辑器中实际测量过。**
> 按下方规则编写的文件在游戏内可以正常运行，但长按·门扉通道配对检查仅为 Muse Dash (`hwa2`) 专用实现。
> 相关分析请参阅 **[⏱️ 谱面制作耗时](../issues/authoring_time.md)**。

> [!NOTE]
> **反方向已经可用。** 将本游戏的谱面**导入到 Muse Dash** 自 2026-09-20 起已实现自动化。
> 会将键音值 `02`/`03` 的长按也一并读取并转换为长按，门扉 (`04`/`05`) 属于舞台机关因此不迁移。
> 实测 15 首曲目全部配对问题为 0 → **[🎹 键盘 BMS → Muse Dash 双轨导入](keyboard_bms_downmix.md)**

---

## 🎮 1. STARTRAIL (`sxtg2`) 通道与轨道映射

`sxtg2` 的 BMS 解析器会将 BMS 数据通道 (`16, 11~15, 18, 04, 05`) 直接映射到游戏内部的 `laneData` 字典（轨道 0~9）。

### 📌 通道 ↔ 轨道对应表 (`LaneMapping`)

| BMS Editer 轨道 ID | BMS 通道 | 游戏内部 Lane 编号 | STARTRAIL 游戏内判定线 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate (门扉轨道)** |
| **11** | `#xxx11` | **Lane 1** | **键盘 1** (1P Key 1) |
| **12** | `#xxx12` | **Lane 2** | **键盘 2** (1P Key 2) |
| **13** | `#xxx13` | **Lane 3** | **键盘 3** (Lunar 模式中央键) |
| **14** | `#xxx14` | **Lane 4** | **键盘 4** (1P Key 4) |
| **15** | `#xxx15` | **Lane 5** | **键盘 5** (1P Key 5) |
| **18** | `#xxx18` | **Lane 6** | **Red Gate (特殊门扉/切换)** |
| *(特殊)* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close (整体门扉开闭)** |

> [!TIP]
> * 制作 **Solar 模式 (4K)** 时：使用 `11, 12, 14, 15` 键盘与 `16` (Gate)（`13` 号中央轨道留空）。
> * 制作 **Lunar 模式 (5K + Gate)** 时：使用 `11, 12, 13, 14, 15` 全部键盘以及 `16` (Blue Gate)、`18` (Red Gate)。

---

## 🎵 2. 根据键音值 (Note Value) 区分音符类型 (`NoteTypeMapping`)

STARTRAIL 解析器通过槽位中填入的键音编号（Base-36 代码）判别音符的动作方式。

| 键音代码 (2 位) | 3 位代码 | `NoteType` | 动作说明 |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **普通单点音符** |
| **`02`** | `002` | **Long** | **长按起点 (Hold Start)** |
| **`03`** | `003` | **HoldEnd** | **长按终点 (Hold End)** — 解析器与之前的 `02` 配对计算长度并注入游戏 |
| **`04`** | `004` | **Open** | **Gate Open**（门扉开启演出，自动指定 Lane 9） |
| **`05`** | `005` | **Close** | **Gate Close**（门扉关闭演出，自动指定 Lane 9） |

### 长按编写规则示例
在同一轨道（例：1 号键 `#xxx11`）放置长按时：
* 在起点位置放置键音 `02`
* 在终点位置放置键音 `03`
* 解析器 (`PairHoldNotes`) 会在同一轨道上按时间顺序匹配 `02` 与 `03`，生成长按音符对象。（起点/终点不成对时会在日志中记录 Warning）

---

## ⏱️ 3. 时间计算公式与 BPM

`sxtg2` 的 `BmsParser.cs` 直接使用按 Tick 比例计算的公式：

$$\text{Time (秒)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* 读取 BMS 头信息 `#BPM nnn` 作为基础速度。
* 在 BMS Editer 中将网格设为 16 等分（默认）或 12/24/32 等分并放置音符时，`ObjectCount` 会自动按最小公倍数细分序列化，因此可与 STARTRAIL 游戏内音频以零误差完美同步。

---

## 📝 4. 实际 BMS 文本示例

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

*------------------ 小节 000：门扉开启与前奏
#00004:04000000
#00016:0100010001000100

*------------------ 小节 001：1 号键长按 + 门扉单点
#00111:0200000003000000
#00116:0000010000000100
```
