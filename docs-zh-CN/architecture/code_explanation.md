[한국어](../../docs/architecture/code_explanation.md) · [English](../../docs-en/architecture/code_explanation.md) · [日本語](../../docs-ja/architecture/code_explanation.md) · [简体中文](code_explanation.md)

> 本文档为韩语原版的翻译。

# 代码说明书 (Code Explanation)

本文档说明构成编辑器的各个源文件的作用，以及数据在各文件之间如何流动。
新增或删除文件时，请同步更新此表。

---

## 🧭 0. 数据流概览

```
打开      BmsParser ──> BmsChart (音符 · 保留行 · 键音表 · BPM 变化 · 小节长度)
                          │
                          ▼
编辑      网格点击 · 搜索窗口 · 控制面板 ──> MainWindowViewModel 的编辑方法
                          │
                          ▼  所有编辑都会经过 NotifyNotesChanged 这一处
          ├─ EditHistory        记录撤销快照 (整份文档快照)
          ├─ HoldPairingEngine  重新解析长按 · 连打配对 (muse_dash 配置文件)
          └─ 画面刷新            网格 · 统计 · 控制面板

绘制      ChartTimeline (小节位置 <-> 秒) ──> NoteGridControl · OggWaveformControl

保存      BmsWriter ──> SafeFileWriter (保留原编码 · 先写临时文件后替换 · .bak)

导入      KeyboardChartReader ──> LanePlanner ──> DownmixEngine ──> 整份替换文档 (记为一次撤销)
```

---

## 📂 1. Models (数据模型)

| 文件名 | 职责与核心结构 |
| :--- | :--- |
| **[BmsChart.cs](../../muse%20dash%20bms%20editer/Models/BmsChart.cs)** | 整份文档的容器。持有头部 (`Header`)、音符 (`Notes`)、键音表 (`WavTable`)、扩展 BPM 表 (`BpmTable`)、小节长度倍率 (`MeasureLengths`)、BPM 变化 (`BpmChanges`)、不作编辑的原文行 (`PreservedLines`) 以及是否存在条件分支块 (`HasConditionalBlocks`)。集合仅在 `ReplaceContentWith` / `Clear` 处整体替换。 |
| **[BmsHeader.cs](../../muse%20dash%20bms%20editer/Models/BmsHeader.cs)** | 标题 · 艺术家 · 流派 · 基础 BPM · `#PLAYER` (文件值 1/2/3) · `#RANK` · 等级 · 音频偏移 (`AudioOffsetMs`，编辑器专用 `#BMSEDITER_OFFSET`)。扩展头信息不存放在此处，而是保留在保留行中。 |
| **[BmsNote.cs](../../muse%20dash%20bms%20editer/Models/BmsNote.cs)** | 单个音符。包含小节 (`Measure`)、轨道 (`LaneId`)、小节内位置 (`Position`，0.0~1.0)、键音编号 (`WavKey`)、条件分支 (`BranchId`，0 表示在条件外) 以及原文行号 (`SourceLineOrder`)。解析器始终将 `Type` 设为 `Normal` —— 长按不是靠修改音符类型生成，而是由配对检查附加上去的派生信息。网格与搜索传递的参数类型 (`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`, `NoteMoveDirection`, `NoteSelectionSource`) 也在这里。 |
| **[BpmChange.cs](../../muse%20dash%20bms%20editer/Models/BpmChange.cs)** | 曲中单次 BPM 变化（小节、小节内位置、新 BPM）。无论来自 `#xxx03` 还是 `#xxx08`，均以相同形态处理。 |
| **[BmsRawLine.cs](../../muse%20dash%20bms%20editer/Models/BmsRawLine.cs)** | 编辑器不加解析、原样写回的原文行（BGM、BPM 变化、2P 通道、扩展头信息、注释、条件控制行等）。追踪原始行顺序 (`Order`)、条件分支 (`BranchId`) 及是否为控制流 (`IsControlFlow`)。 |
| **[BmsWavItem.cs](../../muse%20dash%20bms%20editer/Models/BmsWavItem.cs)** | 键音列表的一行。将播放用的实际路径 (`FilePath`)、文件中原本写的文字 (`SourceText`) 以及是否从子文件夹推测出同名文件 (`IsPathGuessed`) 分开保存，避免将推测路径写入保存文件中。 |
| **[LaneDefinition.cs](../../muse%20dash%20bms%20editer/Models/LaneDefinition.cs)** | 网格中显示的轨道列表。默认值为 `16 · 11 · 12 · 13 · 14 · 15 · 18`。Muse Dash 读取的通道只有 `13 · 14 · 15 · 18`，其余为键盘编辑器时期保留下来的轨道。 |
| **[GameProfile.cs](../../muse%20dash%20bms%20editer/Models/GameProfile.cs)** | 单个游戏的规则定义。包含长按配对规则 (`HoldRule` — 类型、通道、区分起点/终点的方法 `HoldRoleRule`、配对策略 `HoldPairingPolicy`、作用域 `HoldScope`)、按 UID 判断类型的表 (`UidTable`)、降混用画面布局 (`DownmixLayout`) 及规则验证级别 (`ProfileVerification`)。数据从 `Profiles/*.json` 读取。 |
| **[HoldModels.cs](../../muse%20dash%20bms%20editer/Models/HoldModels.cs)** | 配对检查结果：单个配对 (`HoldLink` — 仅指向头部和尾部音符)、单条诊断 (`HoldDiagnostic` — 孤立起点/终点、顺序颠倒等) 以及汇总两者的 `HoldPairingResult`。 |
| **[WavSearch.cs](../../muse%20dash%20bms%20editer/Models/WavSearch.cs)** | 键音文件名整理 (`CleanName`, `DisplayName`)、场景标签 (`SceneLabel`)、特征提取 (`Traits`) 及空格分词/韩文初声搜索匹配 (`Matches`) 辅助类。 |

---

## ⚙️ 2. Services (引擎)

### 2-1. 文件读写

| 文件名 | 职责与核心技术 |
| :--- | :--- |
| **[BmsParser.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.cs)** | 将 BMS 文件解析为 `BmsChart`。只按字节读取一次，并按 BOM → 严格 UTF-8 → CP932/CP949 的顺序判别编码（`#WAV` 文件名在文件夹中是否真实存在是第一依据）。区分 2 位/3 位键音编码，将非编辑轨道留作原文保留行，同时单独读取 `#xxx02` · `#xxx03` · `#xxx08` 供时间轴使用。条件控制行由 `BranchTracker` 跟踪并为每行标注分支编号（`#IF`~`#ENDIF`；在 `#SWITCH` 内遇到每个 `#CASE` 时关闭前分支并开启新分支）。对外提供 `ReadLinesForAnalysis`，使降混器复用同一套编码判别逻辑。 |
| **[BmsParser.Headers.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Headers.cs)** | 第一阶段头信息读取 (`HeaderReader`)。条件块分支内的头信息将原文保留在原位 (`BmsRawLine.Wav`)，画面与播放则优先使用块外的值，若无则使用第一个分支的值（v0.2.20）。 |
| **[BmsParser.MediaPaths.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.MediaPaths.cs)** | 键音路径解析。打开单张谱面期间使用的文件查找器 (`MediaLookup`) 只读取一次目录列表以减少 `File.Exists` 往返（v0.2.27），若声明位置不存在则从子文件夹文件名索引中查找。 |
| **[BmsWriter.cs](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)** | 将文档写出为 BMS 文本。不输出空值头信息，写出保留的头信息与 `#WAV`（重复编号只保留最后一个）后写出数据行。条件外行按小节 →（原文行、轨道顺序）排序，条件块则按原文顺序**整块**输出，避免条件外行插入 `#IF`~`#ENDIF` 之间 (`GroupConditionalBlocks`)。小节内位置按分母最小公倍数（上限 1920）细分，若超过 1920 则不四舍五入，而是将不超限的音符分组拆分到同一小节·通道的多行中 (`SplitByResolution`)。同小节·同轨道·同位置存在多个音符时也会拆分成多条 `#MMMCC:` 行，而不会互相覆盖。 |
| **[SafeFileWriter.cs](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs)** | 在同文件夹写入临时文件并完整落盘后才替换原文件 (`File.Replace`)。上一版本保留为 `.bak`，在不支持 `Replace` 的驱动器上回退为 `Move(overwrite)`。针对杀毒软件或云盘同步 (OneDrive) 的短暂锁定最多重试 3 次，并自动解除 `.bak` 与目标文件的 `ReadOnly` 属性（v0.1.9）。保存完成后仅清理同目录下超过 1 小时的 `<谱面>.<32位>.tmp` 残留文件（保存途中断电遗留）（`CleanStaleTempFiles`，v0.1.8）。 |
| **[FolderMedia.cs](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs)** | 从曲目文件夹中挑选谱面 · 音频 (OGG) · 视频的规则：若有与文件夹同名的文件则选它，否则按名称排序选第一个。打开文件夹与导入键盘 BMS 共用此规则。 |
| **[WavKey.cs](../../muse%20dash%20bms%20editer/Services/WavKey.cs)** | 集中管理 36 进制键音编号 (`01`~`ZZ`, `001`~`ZZZ`) 的解析、格式化与位数规则。 |
| **[FileAssociation.cs](../../muse%20dash%20bms%20editer/Services/FileAssociation.cs)** | 在当前用户注册表 (`HKCU\Software\Classes`) 中注册/注销 `.bms` · `.bme` · `.bml` 关联。`Unregister()` 仅删除本编辑器注册的关联（不触碰已改为其他程序的扩展名）。`RepairIfStale()` 在启动时**仅当已注册的 exe 已不存在时**重写为当前 exe，修复更新导致的断链而不干扰既有安装。 |
| **[ShellNotify.cs](../../muse%20dash%20bms%20editer/Services/ShellNotify.cs)** | 保存文件时通过 `SHChangeNotify` (`FileChanged`) 通知 Windows 资源管理器。 |
| **[NoteIconImage.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImage.cs)** | 从 `NoteIcons.cs` 拆分出的图像清理逻辑（去阴影 · 裁剪留白 · 去除并扶正锤柄）。纯像素运算，与目录类分开存放。 |
| **[NoteIcons.cs](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs)** | 读取与 `#WAV` 文件名前 6 位 UID 对应的音符图标 (`note_icons/<UID>.png`)（磁盘/像素处理在锁外执行），去阴影并裁剪边距后缓存。速度 2·3 (`yy`) 也映射到速度 1 图标、方向和倍率，若缺少对应速度图片则**共享**速度 1 位图（释放时去重，仅 `Dispose` 一次）。场景切换 (`0004yy`) 不加方向箭头。 |
| **[NoteIconImporter.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImporter.cs)** | 从 Spine Support Tool 渲染文件夹中查找游戏音符、Boss、爱心、音符道具、场景切换 PNG，并以 UID 命名复制到 `%LOCALAPPDATA%\muse dash bms editer\note_icons`。 |
| **[NoteSpeed.cs](../../muse%20dash%20bms%20editer/Services/NoteSpeed.cs)** | 存放 Muse Dash 音符速度 (1~3) 的判别与转换规则 (`NoteSpeed`)。 |
| **[SceneSwap.cs](../../muse%20dash%20bms%20editer/Services/SceneSwap.cs)** | 负责 `SceneUid.Of`（提取文件名前 6 位 UID，`NoteIcons.UidOf`·`WavSearch` 共用）、区间场景/速度替换 (`SceneWavResolver`) 以及起始/恢复场景切换音符 (`0004xx`) 计算。 |
| **[AppSettings.cs](../../muse%20dash%20bms%20editer/Services/AppSettings.cs)** | 将每次启动不应重置的值（缩放 · 视图方向 · 圆形外观 · `ShowNoteSpeed` · 播放倍速 · 键音音量 · 窗口位置 · 最近 10 个文件）保存到 `%LocalAppData%\muse dash bms editer\settings.json`。支持 schema 版本控制、范围修正 (`Sanitize`)、损坏文件备份 (`.corrupt.bak`)，仅在实际应用中启用 (`EnableDesktopServices`)，不影响无头测试。通过 `UnknownFields` (`[JsonExtensionData]`) 保留未知字段并原样写回，且不降低 schema 版本号，因此**在版本间切换也不会丢失设置**。读取时清理超过 1 天的 `settings.json.*.tmp`（v0.1.8）。 |
| **[AutoSaveStore.cs](../../muse%20dash%20bms%20editer/Services/AutoSaveStore.cs)** | 在 `%LocalAppData%\muse dash bms editer\` 下原子化地写入、恢复并清理按会话隔离的自动保存 (`autosave\`，最近 5 份，`session.lock` 保护) 与保存前备份 (`backups\`，最近 10 代 + `original.bms`)。即使 `meta.json` 缺失或损坏，只要存在谱面就会以“无标题”·音符数未知 (-1) 列入恢复列表，并清理超过 1 天且无谱面无锁定的空文件夹（v0.1.8）。 |
| **[CrashLog.cs](../../muse%20dash%20bms%20editer/Services/CrashLog.cs)** | 线程安全地将未捕获异常写入 `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss-fff.log`，仅保留最近 20 个文件。 |

### 2-2. 时间轴 · 撤销

| ファイル名 / 文件名 | 职责与核心技术 |
| :--- | :--- |
| **[ChartTimeline.cs](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs)** | **负责“小节位置 ↔ 秒”转换的唯一位置**。基本公式为 `tick × 240 / bpm`，并在每个小节边界累计小节长度倍率 (`#xxx02`) 与 BPM 变化 (`#xxx03`/`#xxx08`)。网格线、音符、点击、播放与键音全部向它查询。→ [bpm_sync_principles.md](bpm_sync_principles.md) |
| **[EditHistory.cs](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)** | 撤销 / 重做栈。每次编辑后保存整份文档的完整副本快照 (`EditSnapshot`)，最多保留 100 步；若所有快照包含的总音符数超过 `MaxTotalNotes` (60 万)，则从最旧的开始丢弃（至少保留 `MinDepth` 10 步）。无需为每个命令编写逆运算，因此不会遗漏任何编辑路径。 |

### 2-3. 音频

| 文件名 | 职责与核心技术 |
| :--- | :--- |
| **[OggDecoder.cs](../../muse%20dash%20bms%20editer/Services/OggDecoder.cs)** | 使用 NVorbis 将背景音乐 (OGG) 一次性解码为 PCM16，播放与波形共享同一结果。即使解码器输出样本数多于或少于预估，也会调整数组并按实际采样数重算时长。 |
| **[OggAudioPlayer.cs](../../muse%20dash%20bms%20editer/Services/OggAudioPlayer.cs)** | 通过 `[LibraryImport]` 直接调用 `winmm.dll` 的 `waveOut` 进行播放。通过修改设备采样率实现播放倍速，因此音高会随倍速同步降低。播放位置直接向音频设备查询 (`GetPlayedSeconds`)，而非使用系统时钟。 |
| **[OggPeakLoader.cs](../../muse%20dash%20bms%20editer/Services/OggPeakLoader.cs)** | 生成波形柱（每秒 80 格，32~100,000 格）与起音。起音不绘制在屏幕上，仅用于 ⚡ 偏移自动对齐 (`TryDetectAudioOffsetMs`)。将“桶 i = i × 时长 ÷ 数量 时刻”的规则 (`GetBucketRatio` / `GetBucketRange`) 集中在此一处。 |
| **[IbmscBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/IbmscBpmDetector.cs)** | 按相同数值移植自 iBMSC MD 的自动 BPM 测量。与原版的区别仅在于范围 (60~199.99) 与 0.01 步长，并保留了仅用 cos 评分的局限性（相位偏移时会算出错误 BPM，小数点不可信）。 |
| **[PreciseBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/PreciseBpmDetector.cs)** | 精确到小数位的 BPM 测量。在五频段起音曲线 (`BuildOnsetCurve`，5ms 分桶) 上采用复指数内积幅值 + 2·4 倍拍加权。起音曲线与 `GridFitAdvisor` 共用。 |
| **[GridFitAdvisor.cs](../../muse%20dash%20bms%20editer/Services/GridFitAdvisor.cs)** | 判定“可用波形对齐 / 需用耳朵听”。按每 8 小节分段检查起音是否集中在 16 分网格某一侧，若连续 3 个及以上分段同向偏移 ≥ 25ms 则返回 `Listen`。刻意不展示原始数值。 |
| **[KeySoundPlayer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)** | 键音混音器。将预先解码的 PCM 叠加输出到独立的 `waveOut` 流（44.1kHz 立体声，3 个约 23ms 缓冲，最多 64 声部），确保和弦与长键音不断音。设备出错时自动重新打开，仅对解码失败的文件回退到 Win32 `PlaySound`。解码失败（被锁定或损坏的文件）不会永久缓存，2 秒后重新读取（v0.1.8）。 |
| **[AudioOutput.cs](../../muse%20dash%20bms%20editer/Services/AudioOutput.cs)** | 全局关闭设备声音输出的开关，供测试与自动化运行使用，界面上不展示。 |
| **[StallDetector.cs](../../muse%20dash%20bms%20editer/Services/StallDetector.cs)** | 通过耗时检测音频设备在无报错情况下的停滞。键音混音器 (1 秒) 与背景音播放器 (3 秒) 共用（v0.2.29）。 |
| **[WavDecoder.cs](../../muse%20dash%20bms%20editer/Services/WavDecoder.cs)** | 将键音 WAV (8/16/24/32bit PCM、IEEE Float、`WAVE_FORMAT_EXTENSIBLE`) 与 OGG 解码为 44.1kHz 16bit 立体声，并通过线性插值重采样。 |

### 2-4. 长按配对 (`Services/Holds/`)

| 文件名 | 职责与核心技术 |
| :--- | :--- |
| **[GameProfileCatalog.cs](../../muse%20dash%20bms%20editer/Services/Holds/GameProfileCatalog.cs)** | 读取内嵌于 exe 的 `Profiles/*.json`，若 exe 旁存在 `profiles` 文件夹则覆盖同 ID 配置。读取时拒绝缺少规则的配置文件。根据谱面路径的文件夹名推测游戏 (`DetectFromPath`，供降混器使用)。 |
| **[HoldPairingEngine.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPairingEngine.cs)** | 按每条规则筛选对应音符，按 `(条件分支, 轨道)` 分组并按时间排序后应用配对策略。不修改 `Chart.Notes`，每次编辑都整体重新计算。 |
| **[HoldRoleClassifier.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | 判定单个音符属于起点、终点还是配对序列成员（键音值 / 文件名关键词 / 文件名 UID / 文件名基本名称）。Muse Dash UID 由 `UidTypeResolver` 按 **前 4 位 → 第 3~4 位** 顺序读取（防止爱心 `0002xx` 被误判为长按）。 |
| **[HoldPolicies.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPolicies.cs)** | 从游戏模组移植的五种配对策略 (`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`) 及诊断文本。Muse Dash 使用 `Alternate`（同通道中奇数=起点，偶数=终点）。 |

### 2-5. 键盘 BMS 降混 (`Services/Downmix/`)

→ 用法与规则见 [keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md)

| 文件名 | 职责与核心技术 |
| :--- | :--- |
| **[KeyboardChart.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChart.cs)** | 从键盘谱面读出的音符 (`KeyboardNote` — 通道、位置、普通/长按起点/长按终点) 与谱面摘要 (`KeyboardChart`)。 |
| **[KeyboardChartReader.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)** | 读取 1P 键盘通道 (`16 11 12 13 14 15 18 19`)。不读取 2P · `51~59` · `#LNOBJ`，若存在游戏配置文件则同时丢弃该游戏不视为音符的通道。长条借助配置文件的配对规则 (`HoldPairingEngine`) 标记为起点与终点音符。 |
| **[LanePlanner.cs](../../muse%20dash%20bms%20editer/Services/Downmix/LanePlanner.cs)** | 为每个通道决定地面、空中或交替分配，分三步：按通道号猜测 → 用游戏画面布局 (`DownmixLayout`) 覆盖 → 若地面比例超出 45~55%，则将较重一侧改为交替。 |
| **[DownmixEngine.cs](../../muse%20dash%20bms%20editer/Services/Downmix/DownmixEngine.cs)** | 将音符放置到地面 (`13`) · 空中 (`14`)。若目标位置已有音符则移至另一侧轨道，若两侧都满或正处于长按跨越中则丢弃。长按的起点和终点会放在同一侧轨道，以免配对奇偶错位。同时生成结果弹窗所需的统计数据 (`DownmixReport`)。 |
| **[MuseDashKeyResolver.cs](../../muse%20dash%20bms%20editer/Services/Downmix/MuseDashKeyResolver.cs)** | 为转换后的音符准备键音编号。导入时通过 `CreateDefinitions` 在空编号上新建 6 条场景 1 音符定义。`Resolve`（从现有键音表中查找）目前仅用于 `HasMuseDashKeysounds` 和测试。 |

---

## 🎮 3. Profiles (游戏规则 JSON，内嵌于 exe)

| 文件名 | 使用位置 |
| :--- | :--- |
| **[muse_dash.json](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json)** | **编辑器长按 · 连打配对检查使用的唯一配置文件** (`MainWindowViewModel.Holds`)。包含 UID 表与 `Alternate` 规则。 |
| [startrail.json](../../muse%20dash%20bms%20editer/Profiles/startrail.json) · [gunvolt.json](../../muse%20dash%20bms%20editer/Profiles/gunvolt.json) · [stargazer.json](../../muse%20dash%20bms%20editer/Profiles/stargazer.json) · [deflate.json](../../muse%20dash%20bms%20editer/Profiles/deflate.json) · [unbeatable.json](../../muse%20dash%20bms%20editer/Profiles/unbeatable.json) | **仅在导入键盘 BMS 读取源谱面时**使用。包含长按规则与依据引用 (`source`)，上述 5 个配置文件均包含画面布局 (`downmix`)。 |

---

## 🖥️ 4. ViewModels (MVVM 视图模型)

`MainWindowViewModel` 拆分为 13 个 partial 文件。

| 文件名 | 职责与特点 |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs)** | 核心中枢。负责头信息与网格设置绑定、时间轴 (`Timeline`)、小节数（以音频和谱面中较大者为下限）、音频偏移与自动对齐 (`TryDetectAudioOffsetMs`)、修改标记 (`IsDirty`) 与标题栏、`Dispose`。 |
| **[MainWindowViewModel.Editing.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | 音符放置 · 删除 · 移动（只要有一个无法移动则全部保持原位） · 小节复制 · 批量替换键音 · 选择。**所有编辑都会经过 `NotifyNotesChanged`**，在此同步触发撤销记录与长按配对重算。 |
| **[MainWindowViewModel.Editing.Extended.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.Extended.cs)** | 全选 (`Ctrl+A`) · 剪切 (`Ctrl+X`) · 复制 (`Ctrl+C`) · 光标位置粘贴 (`Ctrl+V`) · 左右镜像 (`Ctrl+M`) · 对齐当前网格 (`Ctrl+Q`)，以及将拖动编辑合并为单次撤销的编辑批处理 (`Begin/CommitNoteEditBatch`)。 |
| **[MainWindowViewModel.History.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs)** | 撤销 / 重做命令及快照捕获与恢复。保存音符、键音表与选中状态，仅在撤销键盘 BMS 导入时连同头信息与保留行一起恢复整份文档。 |
| **[MainWindowViewModel.Holds.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | 使用 `muse_dash` 配置文件重新解析配对 (`RecomputeHolds`)，向网格输出条身 (`HoldLinks`)、警告音符 (`HoldProblemNotes`)、状态栏摘要与检查器列表。 |
| **[MainWindowViewModel.Loop.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 区间循环 (A-B)（移植自 rhythm bms editer）。区间不存秒数而存**小节位置** (`LoopStartPosition`/`LoopEndPosition`，未设置时为 `NaN`)，因此更改 BPM 或偏移后仍指向同一小节。光标 → 小节使用 `PlaybackPositionSeconds + AudioOffsetSeconds`（与粘贴公式相同）。播放侧由 `Playback` 调用 `TryGetLoopSeconds`（音频时间，在音频末尾截断）、`ShouldWrapLoop` 与 `LoopPlayStart`。不写入文件，由 `ResetDocumentState` 清除。 |
| **[MainWindowViewModel.Playback.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | 播放 / 停止、拖动定位（拖动中仅移动光标，松开时从该处播放一次）、以 16ms 定时器读取设备播放位置并移动光标、二分查找该区间的音符键音并触发。触发窗口由 `KeySoundWindow` 控制：设备位置回跳时清空，定时器延迟时仅触发最近 0.25 秒以防扎堆发声。 |
| **[MainWindowViewModel.FileIO.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | BMS 打开 / 保存（若遇到原编码无法容纳的字符则回退为 UTF-8 并提示）、OGG 异步加载（失败时仍保留现有音频）、视频关联、新建文件。将头信息同步到界面的 `PullHeaderFromChart` 及其反向方法 `CopyHeaderTo` 位于此处。 |
| **[MainWindowViewModel.Downmix.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs)** | 键盘 BMS 导入。拒绝含条件块的谱面，生成音符定义，经覆盖确认后整体替换文档（记为一次撤销），同时打开原文件夹中的音频与视频，并生成结果弹窗文案 (`DescribeDownmixReport`)。 |
| **[MainWindowViewModel.AutoSave.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.AutoSave.cs)** | 周期性自动保存定时器、紧急保存 (`EmergencySave`)、恢复 (`RecoverAutoSave`)、外部修改检测 (`HasExternalChange` / `ShouldNotifyExternalChange`) 及设置应用/保存。 |
| **[MainWindowViewModel.Scenes.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Scenes.cs)** | 区间场景替换 (`ConvertSectionToScene`)。将小节范围内的音符替换为所选场景的对应键音，并插入进入/返回场景切换音符（即使新增了 `#WAV` 也记为一次撤销）。 |
| **[MainWindowViewModel.Speed.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Speed.cs)** | 批量更改音符速度 (`ConvertNotesToSpeed`)。将所选音符替换为目标速度 (1~3) 的键音，需要时自动补充 `#WAV` 定义（记为一次撤销）。 |
| **[ControlPanelViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)** | 🎛️ 控制面板。继承 `NoteStatsViewModel` 的统计结果，在网格上选中所选轨道·键音行对应的音符并滚动到该位置，执行试听、批量替换编号及确认后批量删除。 |
| **[NoteStatsViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteStatsViewModel.cs)** | 📊 统计窗口（只读）。在单次循环中统计实际使用的各轨道·各键音音符数。汇总规则仅在此一处。 |
| **[NoteSearchViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 搜索 / 删除 / 替换窗口。按小节范围、键音编号范围、轨道和选中状态查找音符，并执行选中、删除、改号与跨小节移动复制。 |
| **[WavPaletteViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 键音调色板窗口。直接读写主视图模型的 `SelectedWavItem`，始终与侧边栏列表指向同一画笔。支持搜索词过滤与 4 档显示尺寸。 |
| **[WavTraitFilter.cs](../../muse%20dash%20bms%20editer/ViewModels/WavTraitFilter.cs)** | 🎨 调色板与 🎛️ 控制面板共用的 4 个下拉筛选器（场景 · 类型 · 位置 · 速度）。 |
| **[OwnerObservingViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | 辅助窗口视图模型的基类。将订阅主视图模型事件与关闭窗口时取消订阅成对绑定。 |
| **[BulkObservableCollection.cs](../../muse%20dash%20bms%20editer/ViewModels/BulkObservableCollection.cs)** | 整体替换元素并只发出一次 `Reset` 通知的集合，避免打开谱面时按键音数量反复触发重算。 |

---

## 🎨 5. Views & Controls (界面)

| 文件名 | 职责与渲染机制 |
| :--- | :--- |
| **[MainWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml)** | 顶层主窗口：菜单、工具栏、网格与波形、右侧面板（长按检查器、视频、头信息、网格设置、音频偏移、键音列表）以及状态栏。处理全局快捷键 (`Ctrl+N/O/S/Z/Y`, `Space`, `Delete`, 方向键, `Esc`)、未保存关闭时的三选一提示、每种辅助窗口仅开一个、中键拖动定位及播放光标跟随。 |
| **[TimelineControlBase.LoopRegion.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | 在网格和波形上以相同方式绘制区间循环带与 A·B 线。小节位置 → 坐标采用与音符相同的规则 (`MeasurePositionToTimeline`)。带状区域画在网格线下方、边界线画在网格线上方以防被小节线遮挡，`"A"`/`"B"` 字母仅画在波形上以免遮住第一轨道的音符。 |
| **[TimelineControlBase.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs)** | 网格与波形共用的基类。管理缩放·BPM·时间轴属性、时间轴长度公式 (`ComputeTimelineLength` — 主窗口也调用它)、网格线枚举 (`EnumerateGridLines`)、带音频偏移的比例转换 (`AudioRatio`)，以及播放光标与 BPM 更改闪烁。→ [grid_specification.md](../specifications/grid_specification.md) |
| **[NoteGridControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs)** | 绘制网格盘与音符。先于音符绘制长按·连打条身（黄·粉），并在配对出错的音符外围绘制橙色虚线。处理左键放置（网格吸附开/关）、右键删除与框选（`Ctrl`/`Shift` 追加，仅对矩形时间区间二分查找）。网格和音符**仅绘制可见区间**（背景矩形因需接收点击而不裁剪），每次渲染/点击通过 `CaptureAxis()`/`CaptureNoteStyle()` 一次性读取属性。在音符图片右上角绘制出现方向三角形（速度圆圈因干扰方向识别已移除），开启 `ShowNoteSpeed` 时在左上角额外绘制速度数字徽标（默认关闭，保存于 `settings.json`）。 |
| **[OggWaveformControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/OggWaveformControl.cs)** | 绘制音频波形柱与小节号·秒数标签 (`#003 (5.7600s)`)。起音竖线因干扰判断已移除（勿重新加入）。支持左键点击·拖动移动播放位置。 |
| **[VideoPreviewControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)** | 将 WebView2 窗口贴靠在网格旁播放视频（加载视频时延迟初始化），通过虚拟主机打开本地文件，每 0.2 秒对齐一次播放进度。→ [video_ogg_principles.md](video_ogg_principles.md) |
| **[NumberBox.cs](../../muse%20dash%20bms%20editer/Views/Controls/NumberBox.cs)** | 用于规避 Avalonia 12 `NumericUpDown` 的 UIA `decimal` 异常的数字输入控件。 |
| **[ConfirmWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml)** | 统一承载确认/取消、纯提示以及保存/不保存/取消三选一的对话框。直接关闭窗口时始终返回“取消”。 |
| **[ControlPanelWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ControlPanelWindow.axaml)** | 🎛️ 控制面板窗口（非模态）。列表项本身不绑定命令，所有点击操作均通过列表外的按钮触发。 |
| **[NoteSearchWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml)** | 🧰 搜索 / 删除 / 替换窗口（非模态），按 `Esc` 关闭。 |
| **[NoteStatsWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteStatsWindow.axaml)** | 📊 统计窗口（非模态，只读）。 |
| **[WavPaletteWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/WavPaletteWindow.axaml)** | 🎨 键音调色板窗口（非模态），支持一次添加多个 WAV。 |

`MainWindow` 后台代码按职责拆分为 6 个 partial 文件（行为保持不变，将原本 1,100 行的单文件拆分）：

| 文件 | 负责内容 |
| :--- | :--- |
| `MainWindow.axaml.cs` | 构造函数 · 视图模型连接 · 窗口关闭确认 · 随视图模型属性变化更新网格方向/滚动/播放光标跟随 |
| `MainWindow.Files.cs` | 打开 · 保存 · 加载文件夹/音频/视频 · 导入键盘 BMS · 添加键音 · 文件关联 |
| `MainWindow.Keyboard.cs` | 快捷键（隧道阶段 `Space`、`Ctrl` 组合键、网格编辑键、单键快捷键） |
| `MainWindow.Tools.cs` | 弹出非模态辅助窗口（搜索 · 统计 · 控制面板 · 键音调色板）、导入音符图片 |
| `MainWindow.Scrub.cs` | 波形·网格上的鼠标拖动定位、播放中点击停止 |
| `MainWindow.Desktop.cs` | 仅在实际应用中启用的服务（设置 · 自动保存 · 拖放 · 单实例接收 · 外部修改检测） |

---

## 🚀 6. 应用入口 · 发布

| 文件名 | 职责 |
| :--- | :--- |
| **[Program.cs](../../muse%20dash%20bms%20editer/Program.cs)** | 启动 Avalonia 应用。未处理异常记录到 `%LocalAppData%\muse dash bms editer\logs\`（`Services/CrashLog.cs`，仅保留最近 20 个，清理旧 `crash-*.log`）。**单实例**：通过命名互斥锁 (`Local\MuseDashBmsEditer_SingleInstance`) 查找已打开的窗口，若存在则通过按会话区分的命名管道 (`MuseDashBmsEditer_IpcPipe_{SessionId}`) 传递命令行谱面路径并退出，接收端通过 `App.RaiseExternalOpenRequested` 打开谱面。 |
| **[App.axaml / .cs](../../muse%20dash%20bms%20editer/App.axaml)** | 应用 Fluent 主题并创建主窗口。 |
| **[personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml)** | 1 号个人版 (`muse dash 1 bms editer 1.exe`，内嵌资源) · 2 号发布版 (`muse dash 1 bms editer 2.exe`，分离资源) 单文件 exe 发布配置文件。 |

---

## 🐍 6-1. CLI 辅助工具 (`tools/`)

| 文件名 | 职责 |
| :--- | :--- |
| **[downmix_variety_master.py](../../tools/downmix_variety_master.py)** | 将键盘 BMS（Sixtar Gate 等）转换为 Muse Dash 双轨 (`hwa2.bms`) 的有机降混 CLI。支持乐句聚类、长跨度段落主题、Boss 演出、高潮场景切换及超过 1920 分辨率的小节拆分。 |
| **[convert_circle_cover.py](../../tools/convert_circle_cover.py)** | 将曲目文件夹中的 `cover.png` 备份为 `cover_orig.png` 后，原子化应用居中 1:1 裁剪与 4 倍超采样圆形遮罩的 Python CLI。 |

---

## 🧪 7. 测试 (`muse dash bms editer.Tests/`)

基于 xUnit + Avalonia Headless（截至 v0.2.3 共 **537 个**测试）。由于无头窗口共用同一个调度线程，因此禁用了并行执行 (`AssemblyInfo.cs`, `HeadlessAppFixture.cs`, `HoldTestSupport.cs`)。

| 分组 | 文件 |
| :--- | :--- |
| 文件往返 · 保存安全 | `BmsRoundTripTests` · `RoundTripCleanlinessTests` · `SaveIntegrityTests` (含条件分支块) · `EncodingDetectionTests` · `AudioOffsetTests` |
| 时间轴 · 网格 · 波形 | `ChartTimelineTests` · `GridLineTests` · `WaveformTimeAxisTests` · `TimelineRenderingTests` (叠层控件·视口) |
| BPM · 网格判定 | `IbmscBpmDetectorTests` · `GridFitAdvisorTests` · `GridFitAdviceUiTests` |
| 自动保存 · 设置 | `AutoSaveAndSettingsTests` |
| 编辑 · 撤销 · 修改标记 | `NoteEditingTests` · `EnhancedEditingTests` · `UndoRedoTests` · `DirtyTrackingTests` |
| 长按配对 | `HoldPairingTests` · `HoldRenderingTests` (像素) · `HoldPanelSmokeTests` |
| 音符图片 · 场景 · 速度 · 筛选 | `NoteIconTests` · `NoteIconImporterTests` · `NoteSpeedTests` · `SceneConvertTests` · `WavSearchTests` |
| 降混 | `DownmixTests` · `DownmixRealChartTests` |
| 窗口 · 辅助窗口 | `WindowSmokeTests` · `UndoUiSmokeTests` · `ControlPanelTests` · `LoadPerformanceTests` |
| 音频 · 容错 · 其他 | `KeySoundPlayerTests` · `PlaybackSpeedAndKeySoundTests` · `LoopPlaybackTests` (区间循环：实际播放回绕 · `[`/`]`/`L` 键 · 循环带像素) · `FolderMediaTests` · `AuditResilienceTests` · `AuditV017Tests`~`AuditV024Tests` 及自 `AuditV0216Tests` 起按版本划分的套件 · `RepositoryConsistencyTests` (版本·SDK·打包规则·文档链接) · `ChartFuzzTests` (随机 600 张谱面打开→保存→打开) |

> `DownmixRealChartTests`、`DownmixTests`、`HoldPairingTests`、`NoteIconImporterTests` 中的“真实谱面/资源”测试会读取本开发机上的游戏文件夹 (`H:\…`)。
> 在没有该文件夹的电脑上，它们只会输出一行日志并**通过**（不计为跳过）。
