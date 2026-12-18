[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文档为韩语原版的翻译。

# 📚 BMS Editer 文档库 (Documentation Index)

汇总 BMS Editer 项目的设计架构、技术实现原理、各游戏模组对接指南、功能规范书及问题追踪的官方文档中心。

> [!TIP]
> **如果您是来使用编辑器的，请先阅读这三篇文档。**
> * 📖 [使用说明书](guides/editor_manual.zh-CN.md) — 点哪里会触发什么功能，鼠标、键盘与辅助窗口全解析
> * 🧯 [故障排除](guides/troubleshooting.zh-CN.md) — 打不开 · 没声音 · 按键跑到别处 · 游戏内表现不一致
> * ✅ [放入游戏前检查清单](guides/release_checklist.zh-CN.md) — 保存前快速核对的十条要点

---

## 📁 按文件夹划分的文档结构 (Structure)

```
docs/
├── README.md                          # [当前文件] 文档总索引与导航指南
├── architecture/                      # 架构与核心引擎实现原理
│   ├── code_explanation.md            # 源代码整体结构及各模块/类详细说明
│   ├── bpm_sync_principles.md         # BPM 变化(#xxx03/#xxx08)与变拍(#xxx02)同步原理
│   └── video_ogg_principles.md        # 底层音视频联动与起音(Onset)检测原理
├── guides/                            # 🎮 操作指南及各游戏模组/谱面注入对接指南
│   ├── editor_manual.md               # 📖 使用说明书 — 界面构成、鼠标/键盘操作、辅助窗口、保存/撤销
│   ├── troubleshooting.md             # 🧯 故障排除 — 按症状排查原因与立即处理方式(含替代方案)
│   ├── release_checklist.md           # ✅ 放入游戏前检查清单 — 编辑器内正常但游戏内出错的排查项
│   ├── beat_sync_workflow.md          # 通过波形、BPM 与播放倍速对齐节拍的作业流程指南
│   ├── keyboard_bms_downmix.md        # 🎹 键盘 BMS (4K/5K/7K) → Muse Dash 双轨导入规则与实测
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) 自制谱面/键音注入指南
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) 元数据/谱面注入指南
│   ├── muse_dash.md                   # Muse Dash (Il2Cpp) 自制谱面映射与永久保存指南
│   └── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6 轨谱面与滑键/精灵指南
├── specifications/                    # 规范与标准定义书
│   └── grid_specification.md          # 小节内网格划分规则与默认行为规范书
├── plans/                             # 🗺️ 动工前编写的计划书 (区分已确认事实与尚属猜测)
│   ├── muse_dash_specialization.md    # Muse Dash 专用化计划 — 配对规则实测、阶段(P0~P4)、风险
│   └── note_circle_icon.md            # 圆形音符内图像 — 可行性、尺寸(1:1, 64×64)、速度测试
└── issues/                            # 质量管理与问题追踪
    ├── known_issues.md                # Bug 修复记录、未解决事项、实机验证检查清单
    ├── authoring_time.md              # ⏱️ 谱面制作耗时警告 · 实测记录 · 改进候选
    └── usability_review.md            # 🧭 实际使用检查 — 🛡️ 安全保护(S) · 使用阻塞点(U-1~U-18)

tools/                                 # (仓库根目录) Python 辅助 CLI 工具
├── downmix_variety_master.py          # 🎹 键盘 BMS -> Muse Dash 有机降混 CLI (乐句/Boss/高潮演出)
└── convert_circle_cover.py            # 🖼️ 游戏内圆盘 UI 用 1:1 圆形封面(cover.png)生成工具
```

---

## 📑 详细文档摘要

### 1. 系统架构与原理 (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.zh-CN.md)**：详细说明 `Models`、`Services`、`ViewModels`、`Views/Controls` 中所有源文件的职责与架构数据流的代码说明书。
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.zh-CN.md)**：阐述如何通过 `ChartTimeline` 统一小节位置 ↔ 绝对时间换算，以及在变拍和变速 BPM 环境下使网格、波形与播放指针精确同步的数学原理。
* **[video_ogg_principles.md](architecture/video_ogg_principles.zh-CN.md)**：说明 Win32 `waveOut` 低延迟音频流、基于 `NVorbis` 的后台解码、基于能量变化率的音频起音 (Onset) 检测，以及 `WebView2` 视频时间轴实时锁定算法。

### 2. 操作指南与各游戏模组对接 (`guides/`)
* **[editor_manual.md](guides/editor_manual.zh-CN.md)**：📖 **使用说明书。** 汇总了界面构成与网格颜色含义、✏️ 选择/编辑模式、全部鼠标与键盘操作（含方向键移动规则）、播放控制、四个辅助窗口（🧰 搜索 · 🎨 调色板 · 📊 统计 · 🎛️ 控制面板）的用途、键音/HEADER/网格设置、撤销范围以及打开/保存行为，并记录了**按键跑到错误位置的情况**及替代方案。
* **[troubleshooting.md](guides/troubleshooting.zh-CN.md)**：🧯 **故障排除。** 按 **症状 → 原因 → 处理方式** 的顺序整理了“无法打开文件 (Access denied)”、听不到键音、`Space` 误触其他按钮、长按检查器 🔴 信息的读法、保存警告与 `.bak`，以及仅在游戏内表现异常的问题。属于编辑器缺陷的条目附带修复前的临时替代方案。
* **[release_checklist.md](guides/release_checklist.zh-CN.md)**：✅ **放入游戏前检查清单。** 将音频偏移为 0 · 长按配对问题为 0 · 游戏不读取的轨道 (`16` `11` `12`) · 未注册编号 · 地面/空中 UID · `#xxx03` BPM 变化 · 键音文件位置 · 保存后重新打开对比数量等要点浓缩为十条，并标明**在编辑器内应该查看哪里**。
* **[keyboard_bms_downmix.md](guides/keyboard_bms_downmix.zh-CN.md)**：🎹 **将键盘型 BMS (4K/5K/7K) 折叠为 Muse Dash 双轨（地面 `13` · 空中 `14`）的导入功能**用法与规则。涵盖读取通道、仅将长按读取为起点/终点音符（依据游戏配置文件的键音值/文件名）的规则、轨道分配、保留与丢弃的内容、自动生成的键音定义，以及 20 首真实谱面的实测数据（保留率 96.4% · 配对问题 0 起）。**输出的是节奏骨架，而非成品谱面。**
* **[beat_sync_workflow.md](guides/beat_sync_workflow.zh-CN.md)**：在固定波形上对齐网格的作业指南。介绍**当仅凭波形无法判断错位时如何降低播放倍速 (0.1x~1.0x) 用耳朵确认**，以及按症状区分原因（音频偏移 / BPM 小数 / BPM 变化·变拍·`#STOP` / 起音置信度）。
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.zh-CN.md)**：在基于 Unity Mono 的 *Sixtar Gate: STARTRAIL* (`sxtg2`) 中，将 BMS Editer 轨道映射到 Solar (4K) / Lunar (5K+Gate) 模式并注入长按 (`02`/`03`) 与门扉开闭 (`04`/`05`) 的指南。
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.zh-CN.md)**：在基于 Il2Cpp 的 *Sixtar Gate: STARGAZER* 中关于四向旋转轨道 (`16, 12, 13, 11`)、基于 `#WAV` 文件名的长按识别，以及无损分数 `Area/BeatInfo` 注入的指南。
* **[muse_dash.md](guides/muse_dash.zh-CN.md)**：适配基于 Il2Cpp 的 *Muse Dash* 双轨（地面/空中）结构的谱面映射 (`13, 14, 15, 18`)、6 位 UID 对象指定、长按/连打自动匹配及永久保存 (Archive) 指南。
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.zh-CN.md)**：在基于 Unity Mono 的 *GUNVOLT RECORDS Cychronicle* (`GRC2`) 中的左右 6 轨映射 (`16, 11, 12` vs `14, 15, 18`)、8 方向滑键 (`03~0A`) 与精灵弧线 (`11~18`, `1A/1B`) 注入指南。

### 3. 规范与行为标准 (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.zh-CN.md)**：定义每小节默认 16 等分（16 分音符吸附）的网格渲染规则、缩放比例以及主拍线 (Beat Line) 区分逻辑的规范。

### 4. 动工前计划 (`plans/`)
* **[muse_dash_specialization.md](plans/muse_dash_specialization.zh-CN.md)**：🗺️ Muse Dash 专用化计划书。记录从模组源码确认的 12 条配对规则 (F-1~F-12)、分阶段实施顺序 (P0~P4)、风险与**本计划可能出错的位置**，以及尚未决定的事项 (Q-1~Q-4)。**这是一份先写明“哪些已确认、哪些仍属猜测”的文档。**
* **[note_circle_icon.md](plans/note_circle_icon.zh-CN.md)**：🟢 在网格圆形音符内嵌入分类图像的方法。已通过无头渲染器验证到实际像素级别（可行性 · 推荐 1:1 64×64 · 预烘焙方式最快），并**已通过基于 UID 的音符图标 (`NoteIcons.cs`、`NoteIconImporter.cs`) 实现。**

### 5. 问题与质量管理 (`issues/`)
* **[known_issues.md](issues/known_issues.zh-CN.md)**：全面汇总潜在问题的解决过程（条件分支块保留、键音原生混音、渲染完整性、🎛️ 控制面板、撤销 · 长按配对检查器 · 🎹 键盘 BMS 降混、v0.1.6~v0.2.4 审计与优化历史）、当前遗留课题及实机测试确认记录。
* **[usability_review.md](issues/usability_review.zh-CN.md)**：🧭 **实际使用检查（2026-09-24 启动，反映 v0.1.5~v0.2.4 完成情况）。** 按 🥇 → 🥉 顺序整理 **🛡️ 安全保护 (S-1~S-8)** 与 **🧭 易用性 (U-1~U-18)**，并附带实现状态及代码位置。
* **[authoring_time.md](issues/authoring_time.zh-CN.md)**：⚠️ **谱面制作耗时实测与改进记录。** 整理了首次实测（Muse Dash 340 音符 = 约 4 小时）以及加入配对检查、撤销与音符图标后的第二次实测（479 音符 = 约 2 小时，2026-10-19）和剩余改进候选。

### 6. CLI 辅助工具 (`tools/`)
* **[downmix_variety_master.py](../tools/downmix_variety_master.py)**：独立 Python CLI，可将键盘 BMS 转换为应用了 2~3 连打乐句聚类、长跨度段落主题、Boss 演出及高潮场景切换的 Muse Dash 谱面 (`hwa2.bms`)。
* **[convert_circle_cover.py](../tools/convert_circle_cover.py)**：Python CLI，用于将曲目文件夹中的 `cover.png` 备份为 `cover_orig.png` 后，原子化地应用居中正方形裁剪 + 4 倍超采样抗锯齿圆形遮罩。
