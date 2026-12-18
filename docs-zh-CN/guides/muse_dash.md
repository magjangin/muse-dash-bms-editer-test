[한국어](../../docs/guides/muse_dash.md) · [English](../../docs-en/guides/muse_dash.md) · [日本語](../../docs-ja/guides/muse_dash.md) · [简体中文](muse_dash.md)

> 本文档为韩语原版的翻译。

# Muse Dash BMS 编写与对接指南

本文档基于实际模组项目 `H:\source\repos\muse dash test` 中的 `muse dash test/Bms/BmsParser.cs`、`BmsNoteMatcher.cs`、`BmsWavParser.cs` 实现规范，介绍**用于注入 Muse Dash 的自制 BMS 谱面编写规则**。

> [!NOTE]
> **谱面制作现状**：目前已内置长按·连打配对检查器、`Ctrl+Z` 撤销、键盘 BMS 导入以及音符图标·速度徽标显示，在 2026-10-19 的复测中将 479 音符谱面的制作时间缩短到了约 **2 小时**。
> 详细实测分析与遗留课题请参阅 **[⏱️ 谱面制作耗时](../issues/authoring_time.md)**。

> [!TIP]
> **不必从零开始手动打点。** 只要有同一首曲目的键盘型 BMS (4K/5K/7K)，
> 通过 **编辑 (E) → `导入键盘 BMS（降混）`** 即可一次性得到地面 (`13`)·空中 (`14`) 的配置与长按。
> 生成的只是**节奏骨架**，下方 §2 中的对象类型（爱心·障碍物·Boss）需要人工在其上补充指定。
> → **[🎹 键盘 BMS → Muse Dash 双轨导入](keyboard_bms_downmix.md)**

---

## 🎵 1. Muse Dash 通道映射 (`ChannelToLaneMap`)

Muse Dash 模组解析器读取的通道**只有 `13` `14` `15` `18` 四个**。

| BMS Editer 轨道 ID | BMS 通道 | `BmsLane` 枚举 | 作用 |
|:---:|:---:|:---:|:---|
| **13** | `#xxx13` | **`BmsLane.Note`** | **普通音符通道。** 本编辑器与降混器将**地面**音符放在这里 |
| **14** | `#xxx14` | **`BmsLane.Note`** | **普通音符通道。** 本编辑器与降混器将**空中**音符放在这里 |
| **15** | `#xxx15` | **`BmsLane.BossInOut`** | **Boss 登场与退场事件** |
| **18** | `#xxx18` | **`BmsLane.BossAction`** | **Boss 攻击动作 / 弹幕发射物** |

> [!IMPORTANT]
> **地面/空中由 `#WAV` UID 决定，而不是由通道决定。** 模组会将 `13` 和 `14` 同等读取为 `BmsLane.Note`，
> 音符出现在地面还是空中由 UID 的最后两位决定（→ [§2 表格](#-2-通过-wav-文件名前-6-位-uid-指定对象类型)）。
> `13`=地面 · `14`=空中是本编辑器为了便于辨认而采用的**惯例**。即使把空中 UID 放在 `13` 上，游戏中也会出现在空中。
>
> 不过通道依然很重要：**长按和连打的配对是按通道分别计数的**（→ [§3](#-3-长按-hold-与连打-sandbag-编写规则-bmsnotematcher)）。
> 如果把时间重叠的地面长按和空中长按放在同一通道，配对就会错位。

编辑器网格上还会显示 `16` `11` `12` 轨道，但它们是**游戏不读取的通道**。放在那里的音符会在游戏中静默丢失而不给出任何警告。

---

## 🏷️ 2. 通过 `#WAV` 文件名前 6 位 UID 指定对象类型

Muse Dash 通过 **`#WAV` 文件名开头的 6 位数字 UID** 来指定要击打的怪物或障碍物类型。
这六位数字按两位一组分为三组：

| 位置 | 示例 (`010204`) | 含义 |
|:---:|:---:|:---|
| 第 1~2 位 | `01` | 场景编号 |
| **第 3~4 位** | `02` | **类型**（见下方 §2.2）。代码中按从 0 起始取 `Substring(2, 2)` |
| 第 5~6 位 | `04` | 变体。**`04`~`06` · `10`~`12` · `16`~`18`（各速度 1~3）为空中，其余为地面**（模组的 `ResolveBmsPathway`） |

### 2.1 前缀 (Prefix) 优先映射 (前 4 位)
* `0002xx`：**体力恢复爱心 (HP / Heart)**（音效：`sfx_hp`）
* `0003xx`：**音符 / 分数道具 (Score Note)**（音效：`sfx_score`）
* `0004xx`：**场景切换开关 (Scene Switch)**

### 2.2 UID 第 3~4 位 (`xx`) 对象类型映射
* `xx02xx`：**长按 (Hold / Long Note)**（`NoteType = 3`）
* `xx03xx` 或 `xx09xx`：**障碍物 / 齿轮 (Boss Gear / Obstacle)**（`NoteType = 2`）
* `xx04xx`：**连打 / 沙袋怪 (Sandbag / Multi-hit)**（`NoteType = 8`）
* `xx17xx`：**幽灵怪 (Ghost)**（`NoteType = 4`）
* 其余：**普通怪物 (Normal Note)**（`NoteType = 1`）

### 2.3 偏移增量时间 (`_dt`) 选项
可在文件名末尾附加 `_dt[秒]` 来施加微调偏移（例：`051001_dt0.7.wav`）。

---

## 🥊 3. 长按 (Hold) 与连打 (Sandbag) 编写规则 (`BmsNoteMatcher`)

* **奇数个 = 起点 (Start)，偶数个 = 终点 (End)**：
  * 在同一通道中，一旦出现被判定为 `NoteType = 3`（长按）或 `NoteType = 8`（连打）的键音，第 1 个音符会成为起点，紧接着出现的下 1 个音符会自动匹配为终点。
  * 匹配完成后，系统会自动计算两个音符之间的时间差 (`Duration`) 与 Tick 长度 (`LengthInTicks`) 并注入游戏。

---

## ⏱️ 4. 时间计算公式与 BPM 变更规则

* **基础 Tick 时间公式**：
  $$\text{time += (tick\_delta)} \times 4 \times \frac{60}{\text{BPM}} \quad \left(\text{即 } \text{tick} \times \frac{240}{\text{BPM}}\right)$$
* **BPM 变更写法**：
  * [重要] **不支持通道 `03`（直接 BPM 变更）。** 使用通道 `03` 会输出警告日志并被忽略。
  * 若要在曲目中途修改 BPM，必须先**声明 `#BPMxx [数值]`，再使用 `#xxx08:[编号]` 通道**。
  * 本编辑器**没有用于插入曲中 BPM 变更的界面**。文件里原有的 BPM 变更行会被读取并反映到网格上，
    保存时**按原文写回**。由于 `#xxx03` 行也会原样保留而不会转换成 `08`，
    使用 `03` 的谱面（包括从键盘 BMS 导入的谱面）需要在文本编辑器中手动改为 `#BPMxx` + `#xxx08`，游戏才会生效。

---

## 📝 5. Muse Dash 实际 BMS 文本示例

```bms
#TITLE Muse Dash Custom Track
#ARTIST Modder
#BPM 135
#BPM01 160

* WAV 定义：用前 6 位 UID 指定怪物形态
#WAV01 010101_small_ground.wav    <-- 普通地面怪物
#WAV02 010201_hold_ground.wav     <-- 地面长按 (第 3~4 位为 02)
#WAV03 010401_sandbag.wav         <-- 连打 (第 3~4 位为 04)
#WAV04 000201_hp_heart.wav        <-- 爱心 (前 4 位为 0002)

* 小节 001：地面怪物单点与长按 (13 号通道)
#00113:0100020000000200

* 小节 002：通过 08 通道加速到 BPM 160
#00208:01000000
```
