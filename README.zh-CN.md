[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# 🎵 Muse Dash BMS Editer

**专为将 Muse Dash（喵斯快跑）自制谱面制作成 BMS 文件而开发的编辑器。**

一边查看音频波形一边放置音符，并按照 Muse Dash 的规则保存。
它能在启动游戏之前就检查出普通 BMS 编辑器看不到的 **长按·连打配对**，
并能将网上的 **键盘 BMS（4K/5K/7K）自动转换为 Muse Dash 的两条轨道**，一次性铺好节奏骨架。

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![Avalonia 12](https://img.shields.io/badge/Avalonia_UI-12-8B44AC)
![Windows](https://img.shields.io/badge/platform-Windows-0078D4)
![version](https://img.shields.io/badge/version-0.2.32-lightgrey)
![status](https://img.shields.io/badge/status-testing-orange)

> [!NOTE]
> **这是处于测试阶段的非官方同人工具。** 制作和保存谱面已经可以正常使用，
> 但仍在打磨中，完成一首曲目需要较长时间（→ 参见下方 **当前限制**）。

---

## 🤔 为什么需要专用编辑器？

Muse Dash 自制谱面模组读取的是 BMS 文件。BMS 文件也可以用普通 BMS 编辑器打开，
但 Muse Dash **不是在音符本身，而是在 `#WAV` 文件名中记录音符类型。**

```
#WAV01 011001_normal.wav     ← 普通敌人
#WAV02 010201_hold.wav       ← 长按     （文件名开头 6 位 UID 中第 3~4 位为 02）
#WAV03 010401_sandbag.wav    ← 连打     （第 3~4 位为 04）
#WAV04 000201_hp_heart.wav   ← 爱心     （前 4 位为 0002 —— 即使第 3~4 位为 02 也不是长按）
```

因此在普通编辑器中，**敌人、爱心、长按、连打看起来都是一样的点**。
长按按照“同一轨道上奇数个为起点、偶数个为终点”的规则配对，
只要漏掉一个，之后的所有配对都会错位。过去只有 **启动游戏后** 才能发现这一点。

本编辑器了解 Muse Dash 的这些规则。

| | 普通 BMS 编辑器 | 本编辑器 |
|:---|:---|:---|
| 长按·连打 | 起点和终点是分开的点 | 配对后 **以条身** 绘制（长按为黄色 · 连打为粉色） |
| 配对出错时 | 在游戏中才发现 | **启动游戏之前** 就列出出错的小节 |
| 开始新谱面 | 逐个放置音符 | 导入键盘 BMS，**自动生成节奏骨架** |
| BPM 变速·变拍 | 因编辑器而异 | 读取 `#xxx03`·`#xxx08`·`#xxx02`，使网格、波形和播放位置对齐，保存时保持原文不变 |

---

## ✨ 主要功能

### 🎹 键盘 BMS → Muse Dash 双轨道自动转换
- 只要有同一首曲目的 4K/5K/7K BMS，就能一次性得到 **地面（`13`）·空中（`14`）的配置以及长按**。不需要 Muse Dash 谱面或 WAV 文件。
- 4K 的 1、2 号键 → 地面，3、4 号键 → 空中。7K 的左侧 → 地面，右侧 → 空中，中间键交替分配。
- 如果偏向某一条轨道，会自动调整平衡（实测 20 首曲目的平均地面比例为 50.7%）。
- 长条会转换为同一输出轨道上的长按起点和终点；同时按键或长按重叠时，会移到另一侧轨道。
- 如果原始文件夹中有音频（`.ogg`）或视频，会 **一并打开**，可以立即试听。
- 标题、BPM、变速和小节长度也会一并导入，按一次 `Ctrl+Z` 即可整体撤销。
- 📖 [键盘 BMS 降混指南](docs-zh-CN/guides/keyboard_bms_downmix.md)

### 🔗 长按·连打配对检查器
- 根据 `#WAV` 文件名中的 6 位 UID 区分长按和连打，并按照在同一轨道上出现的顺序进行配对。
- 配对正确时在网格上以条身绘制，错位的位置用 **橙色虚线** 标出。
- 列出配对出错的小节，选择某一行即可跳转到该位置。

### 🎧 一边看波形一边对齐节拍
- 在网格旁边绘制 OGG 音频的 **波形**。
- 打开音频时会测量 **自动 BPM**（iBMSC 方式 · 高精度）并显示，同时提示这首曲目 **可以用波形对齐，还是需要用耳朵听**。
- **⚡ 偏移自动对齐**：分析音频的起音，计算出与 16 分网格最吻合的偏移量。
  偏移 **仅应用于编辑器画面**，不会反映到游戏中。请用测得的数值去修正音频本身（→ [节拍对齐指南](docs-zh-CN/guides/beat_sync_workflow.md#1-从头到尾偏移了固定量)）。
- 可以用 **0.1x ~ 1.0x** 的播放速度慢速收听，用耳朵确认。
- 🔁 **区间循环（A-B）**：用 `[` 设定起点、`]` 设定终点后，只会反复播放该区间。`L` 用于开启/关闭（没有区间时使用所选音符所在的小节，否则使用光标所在的小节）。每修改几个小节时，不必再拖动进度条倒回去。
- 实时混合播放音符键音（WAV/OGG，支持和音和连打）。也可以只关闭键音、单独收听音频。
- 根据播放位置同步显示 BGA 视频。
- 📖 [节拍对齐工作指南](docs-zh-CN/guides/beat_sync_workflow.md)

### ✏️ 编辑工具
- 网格吸附开关（放置连音时关闭）、纵向/横向视图切换、方形/圆形音符外观。
- 🖼️ 导入音符图片后，敌人、Boss、爱心、音符道具和场景切换会 **以游戏中的原样图片** 显示，从上方/下方出现的音符会带有 **方向三角形**。
  勾选右侧面板中的 **显示音符速度**（位于 **隐藏未使用的通道** 下方）后，图片左上角会同时显示速度（1~3）数字徽标（默认关闭）。
- **撤销 / 重做**（`Ctrl+Z` · `Ctrl+Y`）—— 音符和键音表会一起撤销。
- 🧰 条件搜索 · 批量删除 · 批量替换 · 小节移动复制 · **区间场景替换**（将音符键音替换为该场景的键音，并插入场景切换音符）
- 🎛️ 控制面板：按轨道或键音一次性选中音符，进行定位、试听和替换
- 📊 按轨道和键音统计音符

### 💾 不破坏原文件的保存
- 自动识别编码（UTF-8 / BOM / Shift_JIS / CP949）并 **保持不变**。
- 用最小公倍数（LCM）还原原有的小节分割，因此只打开再保存时，内容与原文件相同。
- 按原有结构和顺序保留 `#RANDOM` / `#IF` / `#SWITCH` 条件分支块。
  （写在块内的 `#WAV`、`#BMP` 等头信息行和注释会被移到文件顶部的头信息中）
- 先写入临时文件再替换（原子保存），并将之前的状态保留为 `.bak`。

### ⏱️ 精确时间轴
- 小节位置 ↔ 时间的转换统一在一处（`ChartTimeline`）处理。基本公式为 `time = tick × 240 / bpm`。
- 即使曲中有 BPM 变速（`#BPMxx` / `#xxx08`）和变拍（`#xxx02`），网格、波形和播放位置也能保持对齐。

---

## 🛠️ 制作一张谱面的流程

```
① 开始          导入键盘 BMS（编辑 → 导入键盘 BMS）  或  新建 + 打开 OGG
                  ↓
② 对齐节拍      输入 BPM → 用 ⚡ 偏移测量错位（修正音频）→ 以慢速播放收听确认
                  ↓
③ 放置音符      在地面(13) · 空中(14) 轨道上放置音符 / 修整骨架
                  ↓
④ 指定类型      通过 #WAV UID 指定爱心 · 障碍物 · 幽灵 · Boss 等
                  ↓
⑤ 检查配对      在顶部的长按概要和列表中确认出错的配对
                  ↓
⑥ 保存          Ctrl+S → 用 Muse Dash 自制谱面模组在游戏中确认
```

Muse Dash 的 BMS 规则（通道、UID、长按配对、BPM）整理在 📖 [Muse Dash 对接指南](docs-zh-CN/guides/muse_dash.md) 中。

| 通道 | 作用 |
|:---:|:---|
| `13` | 地面轨道 |
| `14` | 空中轨道 |
| `15` | Boss 登场·退场 |
| `18` | Boss 攻击 |

> 游戏将 `13`、`14` 读取为相同的音符通道，地面/空中由 `#WAV` UID 的最后两位决定。
> `13`=地面 · `14`=空中是本编辑器的惯例。不过，长按和连打的配对是按通道分别计数的。

---

## ⌨️ 快捷键

| 按键 | 操作 |
|:---|:---|
| `Ctrl+N` / `Ctrl+O` | 新建 / 打开 |
| `Ctrl+S` / `Ctrl+Shift+S` | 保存 / 另存为 |
| `Ctrl+Z` / `Ctrl+Y` (`Ctrl+Shift+Z`) | 撤销 / 重做 |
| `Space` | 播放 / 停止 |
| `[` / `]` / `L` | 区间起点（A）/ 区间终点（B）/ 开关区间循环 |
| `↑` `↓` `←` `→` | 移动所选音符（时间 · 轨道） |
| `Delete` | 删除所选音符 |
| `G` / `D` | 开关网格吸附 / 开关垂直位置锁定 |
| `E` | 切换编辑 / 选择模式 |
| `1` `2` `3` `4` `6` `8` | 网格分割 4 · 8 · 12 · 16 · 24 · 32 |
| `Ctrl` + 滚轮 | 以鼠标位置为中心纵向缩放 |
| `Esc` | 取消选择（在辅助窗口中则关闭该窗口） |

鼠标操作和辅助窗口的完整说明请参阅 📖 [使用说明书](docs-zh-CN/guides/editor_manual.md)，遇到问题请参阅 🧯 [故障排除](docs-zh-CN/guides/troubleshooting.md)，
放入游戏之前请查看 ✅ [检查清单](docs-zh-CN/guides/release_checklist.md)。

---

## 🚀 构建与运行

### 环境要求
- **Windows**（音频播放使用 Win32 `waveOut`，视频使用 WebView2）
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### 两种发布版本

| 文件 | 图标 | 组成 |
|:---|:---:|:---|
| `publish/personal/muse dash 1 bms editer 1.exe` | 金色 · 1 | 包括音符图片在内 **全部内嵌在单个 exe 中**（个人用，不上传到仓库） |
| `publish/release/muse dash 1 bms editer 2.exe` | 蓝色 · 2 | 不内嵌图片的 exe + 旁边的 `note_icons/` 文件夹 |

也可以通过窗口标题末尾的 `(1. 개인용)`（“1. 个人用”）/ `(2. 릴리즈용)`（“2. 发布用”）来区分。
由于 .NET 单文件发布的特性，**直接重命名 exe 会导致无法运行** —— 名称由发布配置文件决定。

### 命令

```powershell
# 运行
dotnet run --project "muse dash bms editer/muse dash bms editer.csproj"

# 测试（714 个单元和集成测试，在无界面环境下连窗口一起启动确认）
dotnet test "muse dash bms editer.slnx"

# [推荐] 一键构建（同时构建 1 号个人版和 2 号发布版）
.\build_publish.bat

# 或按配置文件分别发布：
# 1) 1 号个人版 exe（金色图标，资源 100% 内嵌的单个 exe）→ publish/personal/muse dash 1 bms editer 1.exe
dotnet publish "muse dash bms editer/muse dash bms editer.csproj" -p:PublishProfile=personal

# 2) 2 号发布版 exe（蓝色图标，资源文件夹分离式包）→ publish/release/muse dash 1 bms editer 2.exe
dotnet publish "muse dash bms editer/muse dash bms editer.csproj" -p:PublishProfile=release
```

---

## ⚠️ 当前限制

如实记录如下。详情见 [已知问题](docs-zh-CN/issues/known_issues.md)、[谱面制作时间](docs-zh-CN/issues/authoring_time.md)、
[实际使用检查](docs-zh-CN/issues/usability_review.md) 文档。

- **目前仍然耗时较长。** 一张 340 个音符的 Muse Dash 谱面花了约 4 小时，其中一半以上时间用于“确认音符是否放对”。
  加入降混、配对检查、撤销和音符图片之后，一张 479 个音符的谱面花了约 2 小时（2026-10-19 实测 → [谱面制作时间](docs-zh-CN/issues/authoring_time.md)）。
- **发布版本中不包含音符图片。** 这些图片是从游戏中提取的，因此没有放入仓库和发布版本；没有图片时会显示为单色圆形。
  图片需要自行制作：用 [Spine Support Tool](https://github.com/magjangin/spine-support-tool) 从游戏资源包中渲染音符和 Boss，
  然后在编辑器的 **编辑 → 导入音符图片...** 中选择该渲染文件夹，就会自动生成到 `%LOCALAPPDATA%\muse dash bms editer\note_icons`。
  （需要拥有 Muse Dash，且制作的图片仅限个人使用。）
- **降混结果只是节奏骨架。** 应用内置的基本转换器只会从键盘 BMS 中提取地面/空中节奏骨架和长按。
  能一次性加入场景敌人、演出、高潮切换以及 1:1 圆形封面的有机 CLI 流水线，另行提供在 `tools/`（`downmix_variety_master.py`、`convert_circle_cover.py`）中。
- **`#RANDOM` 分支仅作保留。** 无法选择分支进行查看或编辑。
- **仅支持 Windows**。

---

## 📂 项目结构

```
muse dash bms editer/
├── Models/          BMS 谱面、头信息、音符、BPM 变速、游戏配置
├── Services/        解析器/写入器、时间轴、音频解码与播放、安全文件保存
│   ├── Downmix/     键盘 BMS → 双轨道转换
│   └── Holds/       长按·连打配对
├── ViewModels/      MVVM 视图模型 (CommunityToolkit.Mvvm)
├── Views/           窗口以及网格、波形、视频控件
└── Profiles/        各游戏的长按配对规则 (JSON，内嵌于 exe)
muse dash bms editer.Tests/   xUnit + Avalonia Headless 测试 (714 个)
tools/                        有机降混 · 1:1 圆形封面 Python CLI 工具
docs/                         设计原理、各游戏指南、计划书、问题记录
```

代码结构说明见 📖 [code_explanation.md](docs-zh-CN/architecture/code_explanation.md)，完整文档列表见 📖 [docs/README.md](docs-zh-CN/README.md)。

---

## 📜 参考

- 本项目是 **非官方同人工具**，与 PeroPeroGames 无关。Muse Dash 是 PeroPeroGames 的商标。
- 本仓库 **不包含任何游戏文件、音频或谱面。**
- 用于在游戏中加载所制作 BMS 的 **模组不包含在本仓库中。**
- 本项目最初是面向多款节奏游戏的通用 BMS 编辑器，后来收窄为 Muse Dash 专用，
  因此 `docs/guides/` 中仍保留着 Sixtar Gate、GUNVOLT RECORDS Cychronicle 等其他游戏的指南。
