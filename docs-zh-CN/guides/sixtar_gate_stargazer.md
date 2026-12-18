[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](sixtar_gate_stargazer.md)

> 本文档为韩语原版的翻译。

# Sixtar Gate: STARGAZER BMS 编写与对接指南

本文档基于实际模组项目 `H:\source\repos\STARGAZER custom chart` 中的 `src/Bms/BmsChart.cs`、`HookNoteProbes.BmsInject.cs` 以及 `docs/REFERENCE_BMS_CONVERSION.md` 规范，介绍**用于注入 STARGAZER 的 BMS 谱面编写规则**。

> [!WARNING]
> **本游戏的自制谱面直接编写（导出）尚未在编辑器中实际测量过。**
> 按下方规则编写的文件在游戏内可以正常运行，但长按（基于文件名）配对检查仅为 Muse Dash (`hwa2`) 专用实现。
> 相关分析请参阅 **[⏱️ 谱面制作耗时](../issues/authoring_time.md)**。

---

## 🧭 1. STARGAZER 通道 ↔ 方向映射 (`BmsChannelLaneOrder`)

STARGAZER 拥有四方向（上/右/下/左）旋转型轨道。`STARGAZER custom chart` 将 BMS 通道**从 16 号（上）开始按顺时针方向**映射。

| BMS Editer 轨道 ID | BMS 通道 | STARGAZER 游戏内方向 | 备注 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **上 (Top)** | 基准起点 |
| **12** | `#xxx12` | **右 (Right)** | 顺时针 90° |
| **13** | `#xxx13` | **下 (Bottom)** | 顺时针 180° |
| **11** | `#xxx11` | **左 (Left)** | 顺时针 270° |

> [!IMPORTANT]
> * 代码中定义为 `BmsChannelLaneOrder = { 16, 12, 13, 11 }`。
> * 放置在其他通道 (`14, 15, 18` 等) 上的音符会被解析器自动跳过 (Skipped)，并在日志中记录各通道跳过数量。
> * 因此制作 STARGAZER 谱面时，请在 BMS Editer 中**仅使用 `16, 12, 13, 11` 这 4 条轨道**。

---

## 🎯 2. 长按 (Hold) 编写规则 — 基于 `#WAV` 文件名

STARGAZER 模组不是通过声音 ID 数字，而是通过 **`#WAV` 中注册的文件名关键词**来判别长按的起点和终点。

| 文件名条件（不区分大小写） | 判定音符类型 | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold` + (`시작` 或 `start`) | **HoldStart (长按起点)** | `StartPoint` |
| `hold` + (`끝` 或 `end`) | **HoldEnd (长按终点)** | `EndPoint` |
| 其余普通文件名 | **Normal (普通单点)** | `None` |

### 长按编写示例
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- 包含 'hold' 与 'start' (长按起点)
#WAV03 hold_end.wav        <-- 包含 'hold' 与 'end' (长按终点)

* 在小节 005 的右侧 (12 号通道) 放置长按：
#00512:0200000003000000
```
* 在同一轨道上 `HoldStart` 与 `HoldEnd` 必须成对 (Pair) 出现。
* 即使长按跨越小节 (Cross-measure Hold)，起点和终点也会被拆分到不同的 `Area` 中正常注入。

---

## 📐 3. 位置映射原理 — 分数 (Fraction) 无损保留

* STARGAZER 的引擎不以秒 (Seconds) 计算时间，而是将一小节视为一个 `Area`（4 拍），直接使用**分数相对位置 (`BeatIndex / BeatSplit`)**：
  $$\text{beatIndex} = \frac{\text{槽位编号} \times \text{小节拍数}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{槽位总数}}{\text{GCD}}$$
* 由于完全不会产生浮点误差，只要在 BMS Editer 中准确吸附到分割线（16 等分、24 等分等）放置音符，就能以 100% 精度配置到游戏内轨道上。

---

## ⚠️ 4. 注意事项与限制规格

* **音频文件**：BGM 通道 (`#xxx01`) 会被忽略，音频使用曲目文件夹中的单一 `music.ogg` 文件。
* **固定速度**：当前模组引擎仅使用单个 `#BPM nnn` 头信息，不支持小节途中的 BPM 变更 (`#xxx03`, `#xxx08`)、小节长度变更 (`#xxx02`) 与 `#STOP`，请以固定 4/4 拍编写谱面。
