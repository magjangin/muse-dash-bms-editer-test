[한국어](../../docs/architecture/video_ogg_principles.md) · [English](../../docs-en/architecture/video_ogg_principles.md) · [日本語](../../docs-ja/architecture/video_ogg_principles.md) · [简体中文](video_ogg_principles.md)

> 本文档为韩语原版的翻译。

# BMS Editor - 视频与 OGG 音频处理原理 (Video & OGG Audio Principles)

本文档说明 BMS 编辑器在渲染背景视频 (BGA) 预览以及无延迟底层播放和可视化 OGG 音频时的核心技术原理。

---

## 🎥 1. 视频预览 (BGA Sync) 原理

为了在跨平台 UI 框架 Avalonia UI 中实现高性能视频播放，视频预览采用了 **Microsoft WebView2（基于 Chromium 的 WebView）** 技术。

### ① 原生窗口句柄绑定与边界同步
- `VideoPreviewControl` 仅在实际设置视频时（`LoadVideo` 或在视频开启状态下重新挂载时）通过**延迟初始化**获取 TopLevel 窗口的平台句柄（Win32 Window Handle）。对于没有视频的谱面，不会启动 WebView2 进程。
- 通过 `CoreWebView2Environment` 创建 WebView 控制器（`CoreWebView2Controller`），并将其作为子窗口附加到该窗口句柄上。
- 每次布局更新时（`OnLayoutUpdated`、`EffectiveViewportChanged`），将编辑器画面上的控件坐标转换为相对于窗口句柄的绝对坐标，裁剪出与父滚动视口相交的区域，并结合**显示缩放倍率 (DPI Scale)** 实时同步 `Bounds` 和 `IsVisible`。

### ② 绕过 CORS 与本地文件安全策略 (Virtual Host Mapping)
- 为了在绕过 Web 标准安全策略（CORS 等）的同时高速加载本地设备上的大体积视频文件，使用了 WebView2 的**虚拟主机文件夹映射功能**。
- 将视频文件所在的本地目录映射为虚拟源 `bms-video-preview.local`，内部通过 `https://bms-video-preview.local/video_name.mp4` 地址请求并安全加载到 HTML5 视频播放器中。

### ③ JavaScript 交互与帧同步
- 每当视图模型产生播放时间更新时，C# 都会向 WebView2 引擎发送异步脚本执行指令（`ExecuteScriptAsync`）。
- 实时对比浏览器内 HTML5 `<video>` 元素的播放时间（`currentTime`）与编辑器内部播放计时器的绝对时间。
- 仅当差值超过**时间容差 (Tolerance)** 时才立即修正 `currentTime`，并同步播放（`play()`）和暂停（`pause()`）状态，实现紧密的帧同步。

---

## 🎵 2. OGG 音频播放与分析原理

背景音频（OGG）结合了 **Vorbis 解码库** 与 **Windows 底层音频 API P/Invoke**，以最大限度降低音频延迟并提升谱面放置同步精度。

### ① Vorbis 解码 (PCM 转换)
- 由于 OGG 文件为压缩格式，使用 **NVorbis** 库的 `VorbisReader` 读取压缩流。
- 执行解码循环，将压缩音频采样数据直接解压到内存中，形成完整的 **16 位线性 PCM（Pulse Code Modulation）字节数组**。

### ② Windows `waveOut` API 直接控制 (超低延迟播放)
- 为了与音频设备直接通信，使用 C# 源生成器（`[LibraryImport]`）绑定 Windows 多媒体 API `winmm.dll` 中的 `waveOut` 系列原生函数。
- **内存固定 (Memory Pinning)**：为防止垃圾回收器 (GC) 移动已解码 PCM 字节缓冲区的地址，使用 `GCHandle.Alloc(..., GCHandleType.Pinned)` 将内存指针牢牢固定。
- **分段缓冲播放（支持拖动定位 Scrubbing）**：将用户指定的任意播放起始秒数（Seconds）按音频块对齐单位（`BlockAlign`）换算为缓冲区起始偏移字节。将该位置内存地址填入 `WaveHeader` 结构体后，通过 `waveOutPrepareHeader` 和 `waveOutWrite` 立即推入声卡驱动播放队列，从而将音频延迟 (Latency) 降至最低。

### ③ 降采样波形化与起音 (Onset) 检测
- **波形振幅提取**：`OggPeakLoader` 会根据曲目总时长自动计算每秒分析桶数量（默认每秒 80 个）。随后在每个时间块内计算 RMS（均方根）能量值与峰值最大值并进行加权平均，生成用于画面渲染的 `0.0 ~ 1.0` 范围波形音量数据。
- **起音 (Onset) 分析**：为捕捉鼓点或合成器音色等音量瞬间急剧上升的时间点 (Transients)，采用将当前瞬时音量增幅与局部移动平均权重进行比较的起音分析算法。提取到的起音**仅**用于 **⚡ 偏移自动对齐**（`TryDetectAudioOffsetMs`）的输入材料。
  - ❌ 过去曾将起音以竖线形式绘制在波形上（已在 `6c1276f` 中移除）。在声音明明合拍但竖线看起来偏移的曲目（如 With 164 BPM）中反而会干扰判断。**请勿重新绘制。** 取而代之的是下方 ④ 的网格判定提示，仅告知“可以用波形对齐 / 需要用耳朵听”。

### ④ 自动 BPM 与网格判定 (`IbmscBpmDetector` · `PreciseBpmDetector` · `GridFitAdvisor`)
打开音频时，会利用解码后的同一份采样数据在后台通过 `Parallel.Invoke` 并行测量（`LoadOggAsync`）。结果仅作展示，不会自动写入 `#BPM`。
- **iBMSC 方式**：完整移植了 iBMSC MD 的自动 BPM 测量算法使数值完全一致（左声道、50ms 分桶、仅用 cos 的评分）。差异仅在于范围（60~199.99）与步长（0.01）。由于只使用 cos，若拍点未从 0 秒附近开始就会得出离谱数值，且小数部分不可信。
- **精确模式**：将五个频段（`<150 · 150~600 · 600~2.5k · 2.5k~8k · >8kHz`）的 5ms 对数能量增量相加得到起音曲线，使用复指数（`cos + sin`）内积幅值，并将 2 倍、4 倍拍分别按 ½、¼ 权重相加。先以 0.05 步长扫描，再在最高点 ±0.06 范围内以 0.002 步长精细扫描。
- **网格判定**：从同一条起音曲线中提取强峰值作为起音，每次 BPM、偏移或时间轴变化时，按每 8 小节分段检查起音是否偏向 16 分网格某一侧（圆均值）。若连续 **3 个及以上分段**出现集中度 `R ≥ 0.5` 且同向偏移 `≥ 25ms`，则提示“请用耳朵听”。
  - ❌ 早先尝试过的“落在网格 ±15ms 内的起音比例”标准会把自由节奏 (Rubato)、摇摆 (Swing) 和三连音曲目也误判为“需要用耳朵听”。这里关注的是“持续向同一方向偏移”，而非“分散程度”。
