[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](gunvolt_records_cychronicle.md)

> 本文档为韩语原版的翻译。

# GUNVOLT RECORDS Cychronicle (GRC2) BMS 编写与对接指南

本文档基于实际模组项目 `H:\source\repos\GRC2` 中的 `GRC2/Parsers/BmsNoteDataParser.cs`、`Converters/BmsNoteConverter.cs`、`GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` 实现规范，介绍**用于注入 GUNVOLT RECORDS Cychronicle（基于 Unity Mono）的自制 BMS 谱面编写规则**。

> [!WARNING]
> **本游戏的自制谱面直接编写（导出）尚未在编辑器中实际测量过。**
> 按下方规则编写的文件在游戏内可以正常运行，但滑键·精灵配对检查仅为 Muse Dash (`hwa2`) 专用实现。
> 相关分析请参阅 **[⏱️ 谱面制作耗时](../issues/authoring_time.md)**。

> [!NOTE]
> **反方向已经可用。** 将本游戏的谱面**导入到 Muse Dash** 自 2026-09-20 起已实现自动化。
> 会读取键音代码 `02`/`19` 长按与精灵弧线 (`11~18` → `1A`/`1B`) 并转换为长按。
> 实测 5 首曲目因无同时按键而实现 **0 丢弃 1:1 转换** → **[🎹 键盘 BMS → Muse Dash 双轨导入](keyboard_bms_downmix.md)**

---

## 🎮 1. 左/右轨道 ↔ BMS 通道映射 (`ChannelToLaneMap`)

GUNVOLT RECORDS 在画面左/右两个区域各有 3 条子轨道（共 6 轨），与 BMS Editer 的 6 条轨道呈 1:1 匹配。

| BMS Editer 轨道 ID | BMS 通道 | 判定区域 (`IsLeft`) | 子轨道 (`Lane`) | 位置名称 |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **左侧 (Left)** | **Lane 0** | **Left 1 (内侧)** |
| **11** | `#xxx11` | **左侧 (Left)** | **Lane 1** | **Left 2 (中间)** |
| **12** | `#xxx12` | **左侧 (Left)** | **Lane 2** | **Left 3 (外侧)** |
| **14** | `#xxx14` | **右侧 (Right)** | **Lane 0** | **Right 1 (内侧)** |
| **15** | `#xxx15` | **右侧 (Right)** | **Lane 1** | **Right 2 (中间)** |
| **18** | `#xxx18` | **右侧 (Right)** | **Lane 2** | **Right 3 (外侧)** |

> [!TIP]
> BMS Editer 的 `13` 号轨道在 GUNVOLT RECORDS 解析器中未做映射，因此制作 GRC2 谱面时请使用 **`16, 11, 12`（左侧 3 轨）与 `14, 15, 18`（右侧 3 轨）** 共 6 条轨道。

---

## 🎯 2. 根据键音代码 (十六进制) 区分音符类型 (`NoteType`)

GUNVOLT RECORDS 解析器通过十六进制槽位代码值来判别点击、长按、8 方向滑键以及精灵弧线音符。

### 2.1 基础点击与长按音符
* **`01`**：**Touch (普通单点音符)**
* **`02`**：**Hold (长按起点)**
* **`19`**：**HoldEnd (长按终点)**
  * 在同一通道（同轨道 + 同左/右区域）中，`02` 与 `19` 按时间顺序 1:1 配对以计算 `Duration`。

### 2.2 滑键音符 (`03` ~ `0A`：8 方向 Flick)
| 代码 | 方向 | 含义 | 代码 | 方向 | 含义 |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | 左 (←) | **`07`** | `Right` | 右 (→) |
| **`04`** | `LeftUp` | 左上 (↖) | **`08`** | `RightDown` | 右下 (↘) |
| **`05`** | `Up` | 上 (↑) | **`09`** | `Down` | 下 (↓) |
| **`06`** | `RightUp` | 右上 (↗) | **`0A`** | `LeftDown` | 左下 (↙) |

### 2.3 精灵弧线音符 (`11` ~ `18` 起点，`1A`/`1B` 终点)
* **精灵起点 (`11`~`18`)**：逆时针方向 (11=Left, 12=LeftUp, 13=Up, 14=RightUp, 15=Right, 16=RightDown, 17=Down, 18=LeftDown)
* **精灵终点**：
  * **`1A`**：**FairyEnd (Left 左转回旋)**
  * **`1B`**：**FairyEnd (Right 右转回旋)**
* 解析器的 `FairyNoteProcessor` 会在同一轨道内通过 FIFO 队列将 Start (`11~18`) 与 End (`1A/1B`) 连接并构建连接曲线。

---

## ⏱️ 3. 时间与采样计算公式

$$\text{Time (秒)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (48\text{kHz 音频采样基准})$$

* 1 小节 = 4 拍（4/4 拍基准）
* 在 BMS Editer 中对齐小节划分网格放置后，模组的 `NoteCreateDataBuilder` 会自动将其转换为 48,000Hz 精确采样坐标并注入游戏内。

---

## 📝 4. 实际 BMS 文本示例

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ 小节 001：左侧轨道 2 (11) 普通点击与滑键
#00111:0100050001000300    <-- 点击(01)、上滑键(05)、点击(01)、左滑键(03)

*------------------ 小节 002：右侧轨道 1 (14) 长按音符 (02 开始 -> 19 结束)
#00214:0200000000001900

*------------------ 小节 003：左侧轨道 3 (12) 精灵弧线 (13 向上开始 -> 1A Left 转结束)
#00312:130000001A000000
```
