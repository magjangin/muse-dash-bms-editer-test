[한국어](usability_review.md) · [English](usability_review.en.md) · [日本語](usability_review.ja.md) · [简体中文](usability_review.zh-CN.md)

> 本文档为韩语原版的翻译。

# 🧭 实际使用检查 — 使用时会卡住的地方 (2026-09-24)

> [!NOTE]
> * 检查日期：**2026-09-24** · 基准提交 `9a6a010` · 在 229 个测试全部通过的状态下检查
> * 方法：通读全部源码，对疑似异常的操作**实际进行了复现**（向无界面窗口注入鼠标/键盘输入，或将解析器放到真实目录中运行）
> * 如果说 [known_issues.zh-CN.md](known_issues.zh-CN.md) 汇总的是“代码写错了的地方”，本文档则汇总**“代码按预期运行、但使用者会被卡住的地方”**。
>   其他文档里已有记录的改进候选（剪贴板、拖拽移动、A-B 循环等）不再重复列出 → [文末](#-其他文档中已记录的内容)
> * 修复前的绕过方法见 [🧯 troubleshooting.zh-CN.md](../guides/troubleshooting.zh-CN.md)。
> * **进度标记（2026-11-07，基于提交 `10d0e0e` 代码核对）** — ✅ = 已修复，◐ = 部分修复。未标注项本次未复查。
>   ✅ S-7 · ✅ U-10 · ◐ U-11（已加 `G`·`D` 键；✏️ 切换键与数字键网格细分尚无）· ✅ U-12（偏移生效于 `10d0e0e`，长度公式随后统一至 `TimelineControlBase.ComputeTimelineLength`）· ✅ U-13（不再缓存“文件不存在”）· ◐ U-18（仅统计·控制面板支持 `Esc` 关闭）
> * **进度标记（2026-11-09，提交 `b253759`）** — ◐ S-1（日志、继续使用、混音器异常隔离已完成，**紧急保存仍待与 S-3 一起实现**）· ✅ S-2 · ✅ U-1 · ◐ U-2（仅右侧键音列表，🎨 调色板保持原状）· ✅ U-3 · ✅ U-4 · ✅ U-5 · ✅ U-6 · ✅ U-7 · ◐ U-16（仅停止时截断键音，无音量调节）· ◐ U-18（同格重放 · 多选添加键音 · 搜索小节范围）
> * **进度标记（2026-11-09，提交 `45cc589`）** — ✅ S-1（含紧急保存）· ✅ S-3 · ✅ S-4（`backups\` 最近 10 代 + 打开时的原稿）· ✅ S-5（超过 20 个时确认）· ✅ S-8 · ✅ U-8 · ✅ U-9 · ✅ U-11 · ✅ U-14 · ✅ U-15 · ✅ U-16 · ✅ U-17 · ✅ U-18。剩下的是 ◐ U-2 的 🎨 调色板（按文档定位保留为键盘浏览窗口）。
> * **后续加固（v0.2.3）** — ✅ S-1（`Closed` 时紧急保存·WebView 清理及重入/不可见窗口防护）· ✅ U-6（`Path.TrimEndingDirectorySeparator` 规范化及浅层/重解析点防护）· ✅ U-16（自然播完保留余韵，手动停止或打开新文件立即中断）· ✅ [Audio] `KeySoundPlayer` 无削波 `int[]` 累加及 `ResetDocumentState` 音频状态一致性。

**分为两组。**

* **🛡️ 安全防护（S）** — 就算程序崩溃或误点击，也让**工作成果留下来**。这是一首曲目要花约 4 小时的工具（[authoring_time.zh-CN.md](authoring_time.zh-CN.md)），**放在最前**。
  编号沿用最初整理的清单。S-6 在那份清单里空着，本次检查补上的编号是 S-8。
* **🧭 易用性（U）** — 每天都会碰到的别扭之处。按收益从 🥇 → 🥉 排列。

**确认**列 — 🔴 **已复现**（实际运行验证）· 🟠 **代码确认**（读代码即可确定，一点就暴露）

**工作量**列 — 修改体量。**小** = 单文件内几十行，**中** = 一个新功能

---

## 🎯 总览

### 🛡️ 安全防护 — 防止丢失工作 ★ 最优先（合计一两天）

| # | 待办 | 当前状态 | 确认 | 工作量 |
|:--:|:---|:---|:--:|:--:|
| [S-3](#s-3-自动保存) | ✅ **自动保存。** 每 60 秒保存到 `%LocalAppData%\muse dash bms editer\autosave\`（最近 5 份）。下次启动提示恢复 | ~~仅 `Ctrl+S`~~ → `45cc589` 实现 | 🟠 | 中 |
| [S-1](#s-1-全局异常处理) | ✅ **全局异常处理。** 捕获 UI 与后台线程异常，写日志 → 紧急保存 → 选择继续/退出 | ~~无处理器~~ → `b253759`/`45cc589` 实现 | 🟠 | 中 |
| [S-2](#s-2-日志位置) | ✅ **日志位置。** 移至 `%LocalAppData%\muse dash bms editer\logs\`（保留最近 20 份） | ~~exe 目录 `crash.log`~~ → `b253759` 实现 | 🟠 | 小 |
| [S-4](#s-4-bak-只有一份) | ✅ **多代备份。** 在 `backups\` 下保留最近 10 代 + 打开时的 `original.bms` | ~~覆盖单一 `.bak`~~ → `45cc589` 实现 | 🟠 | 小 |
| [S-5](#s-5-批量操作缺少确认弹窗) | ✅ **批量操作确认。** 删除或改号超过 20 个音符时弹窗确认 | ~~直接执行~~ → `45cc589` 实现 | 🟠 | 小 |
| [S-7](#s-7-退出时与混音线程竞态) | ✅ **退出崩溃。** 等混音线程完全结束再释放缓冲区 | ~~只等 300ms 就释放~~ → `10d0e0e` 等线程彻底退出 | 🟠 | 小 |
| [S-8](#s-8-无意中覆盖外部修改过的文件) | ✅ **外部修改检测。** 检测到外部改动时提醒并保护保存/打开 | ~~无条件覆盖~~ → `45cc589` 实现 | 🟠 | 小 |

### 🥇 每天都会碰到且容易修复

| # | 不便之处 | 确认 | 工作量 |
|:--:|:---|:--:|:--:|
| [U-1](#u-1-space-会触发刚点过的按钮) | ✅ (`b253759`) 点击按钮/复选框后仍让 `Space` 归于播放 | 🔴 | 小 |
| [U-2](#u-2-选完画笔后方向键会切走画笔) | ◐ (`b253759`) 解决右侧键音列表的方向键焦点问题（🎨 调色板保留键盘浏览） | 🟠 | 小 |
| [U-3](#u-3-光标在输入框里时-ctrls-无效) | ✅ (`b253759`) 焦点在曲名、BPM 框内时 `Ctrl+S` 等快捷键也能正常生效 | 🟠 | 小 |
| [U-4](#u-4-播放期间点哪里都会停止) | ✅ (`b253759`) 拖动滚动条、滑块等 UI 控件时保持播放不断 | 🟠 | 小 |
| [U-5](#u-5-播放失败时没有任何提示) | ✅ (`b253759`) 音频设备异常导致播放失败时向用户弹窗提示 | 🟠 | 小 |
| [U-6](#u-6-遍历谱面文件夹下全部子目录导致打不开或卡死) | ✅ (`b253759`, v0.2.3 加固) 对盘符根目录和大目录采用异步、深度上限与路径规范化扫描 | 🔴 | 小 |
| [U-7](#u-7-用-ctrlo-打开新文件后播放和上一首音频都还在) | ✅ (`b253759`, v0.2.3 加固) 打开新谱面/文件时停止播放并用 `ClearAudio()` 清空上一首音频 | 🟠 | 小 |

### 🥈 能省掉操作步骤

| # | 不便之处 | 确认 | 工作量 |
|:--:|:---|:--:|:--:|
| [U-8](#u-8-新建谱面的键音表是空的) | ✅ (`45cc589`) 新增从其他谱面导入键音表菜单 | 🟠 | 小 |
| [U-9](#u-9-键音文件缺失时列表里看不出来) | ✅ (`45cc589`) 增强列表中缺失键音文件的标示 | 🟠 | 小 |
| [U-10](#u-10-搜索窗口的长按筛选永远被锁定) | ✅ (`10d0e0e`, 使用 `IsHoldNote`) 启用搜索窗口中的“长按”筛选 | 🟠 | 小 |
| [U-11](#u-11-标签上写着的快捷键-g-d-并不存在) | ✅ (`10d0e0e`·`45cc589`) 支持 `G`·`D` 键、✏️ 切换（`E`）及数字键网格细分（`1~8`） | 🟠 | 小 |
| [U-12](#u-12-中键拖动定位按偏移量错位) | ✅ (`10d0e0e`, `ComputeTimelineLength`) 计入偏移量并统一时间轴长度公式 | 🟠 | 小 |
| [U-13](#u-13-后放进去的键音文件必须重启才能出声) | ✅ (`KeySoundPlayer.GetOrLoad`) 文件缺失仅缓存 2 秒后重试（解码失败不缓存） | 🟠 | 小 |

### 🥉 有了会更顺手

| # | 不便之处 | 确认 | 工作量 |
|:--:|:---|:--:|:--:|
| [U-14](#u-14-设置不会被保存) | ✅ (`45cc589`) 缩放、视图方向、倍速、窗口尺寸等持久化保存到 `settings.json` | 🟠 | 中 |
| [U-15](#u-15-没有最近文件和拖放打开) | ✅ (`45cc589`) 支持最近文件列表与窗口拖放 | 🟠 | 小 |
| [U-16](#u-16-无法调低键音音量且停止播放后仍在响) | ✅ (`b253759`·`45cc589`·v0.2.3) 键音音量滑块及手动停止时调用 `StopAll()` | 🟠 | 小 |
| [U-17](#u-17-纵向缩放只有两倍范围) | ✅ (`45cc589`) 扩大纵向缩放范围（`1~32`）并支持 `Ctrl+滚轮` 缩放 | 🟠 | 小 |
| [U-18](#u-18-零碎细节) | ✅ (`b253759`·`45cc589`) 键音多选添加 · Esc 关闭 · 同格重放 · 搜索小节上限（`9999`）· 按钮文案改进 | 🟠 | 小 |

---

## 🛡️ 安全防护详情

> [!IMPORTANT]
> **请把 S-3 · S-1 · S-2 当作一整套来做。** 三者共用同一个文件夹（`%LocalAppData%\muse dash bms editer\`），
> S-1 的“紧急保存”就是直接调用 S-3 的自动保存函数，分开写会变成两套重复代码。
> 该目录已经被视频预览（WebView2）占用（[`VideoPreviewControl`](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)）。
> 为与原版 `bms editer` 应用区分，当前实际代码使用的是 `%LocalAppData%\muse dash bms editer\`。

### S-3. 自动保存

* **现状** — 保存全靠 `Ctrl+S`。撤销（100 步）只能防止**编辑失误**，一旦程序闪退，连撤销记录也会一并消失。
* **为什么成问题** — 一首曲目要制谱约 4 小时。一次异常退出就会让上次保存以来的全部进度清零，迫使用户时刻惦记着勤按保存。
* **修复方向**
  1. 当 `IsDirty` 为真时，**每 1~3 分钟**写入 `autosave\`。每个文档只留**最近几份**（例如 5 份）。
  2. 正常保存（`MarkClean`）或选择不保存关闭时，删除该文档的自动保存。因此**下次启动时若还留着，就说明上次是异常退出。**
  3. 下次启动发现残留时询问 **“是否恢复？”** — 同时显示原路径、保存时间与音符数。
  4. 撤销历史不恢复；恢复出来的状态直接作为新的撤销起点。
* ⚠️ **暗坑 — `#WAV` 相对路径。** [`BmsWriter.Write`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) 会**以传入的保存路径为基准**计算键音相对路径。
  若直接传自动保存目录，相对路径就会按该目录计算，恢复后一个键音也找不到。
  生成内容时必须**以原谱面路径为基准**（传原路径给写入器），仅把文件写入自动保存目录，并在旁边的小 JSON 里记下原路径。
  恢复时同样要按原目录读取，而 [`BmsParser.Parse`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) 目前只能按**文件所在目录**读取，因此需要一个接收“文本内容 + 基准目录”的新入口。

### S-1. 全局异常处理

* **现状** — 缺少集中捕获异常的处理器（`Dispatcher.UIThread.UnhandledException` · `AppDomain.CurrentDomain.UnhandledException` · `TaskScheduler.UnobservedTaskException` 全无）。
  * 菜单与按钮处理器中有 **12 处是 `async void`**（`MainWindow` 9 · `WavPaletteWindow` 1 · `VideoPreviewControl` 2）。其中漏出哪怕一个异常，程序都会直接闪退。
  * 键音混音线程（[`KeySoundPlayer.AudioLoop`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)）的循环外层没有异常处理。后台线程未捕获异常会**立即终止进程。**
  * [`Program.Main`](../../muse%20dash%20bms%20editer/Program.cs) 的 `try/catch` 写完日志就**继续向外抛**，没有机会保存。
* **修复方向** — 顺序为 **写日志（S-2）→ 紧急保存（调 S-3 函数）→ 弹窗**。
  * UI 线程异常（`Dispatcher.UIThread.UnhandledException`）：可通过 `e.Handled = true` 救回，因此询问 **“保存并退出？ / 继续使用”**。
  * 后台线程异常（`AppDomain…UnhandledException`）：救不回来，只做日志和紧急保存后退出。
  * 即使紧急保存失败也不要再抛出异常，不能让处理器内部的失败掩盖原始报错。
  * 混音线程循环单独用 `try/catch` 包住，**只关掉声音并保住应用。**

### S-2. 日志位置

* **现状** — 把 `crash.log` 写在 **exe 目录**（`AppDomain.CurrentDomain.BaseDirectory`）。
  * 若放在 `Program Files` 等禁止写入的目录，`File.WriteAllText` 会在 **`catch` 内部**抛异常，**把原本的异常也掩盖掉。**
  * 每次覆盖重写，只留一次记录，且只记到了冒泡到 `Main` 的异常。
* **修复方向**（✅ 已实现 — 目录为 `muse dash bms editer`，保留最近 20 份）— 写入 `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss.log` 并吞掉写入异常，由 S-1 处理器调用。
  若能每行附带版本号、当前打开文件路径与最后执行的命令，收到反馈时会更容易复现。

### S-4. `.bak` 只有一份

* **现状** — [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) 通过 `File.Replace` 留下**一份** `谱面.bms.bak`，每次保存都会覆盖。
  在网络驱动器等不支持 `Replace` 的地方，甚至连 `.bak` 都不会生成。
* **为什么成问题** — 一旦遇到“改错了并保存，**又保存了一次之后才发现**”，原始内容就已经没了。关闭应用后撤销记录会清空，救不了这种情况。
* **修复方向** — 二选一。
  * (A) 在 `%LocalAppData%\muse dash bms editer\backups\<谱面哈希>\yyyyMMdd-HHmmss.bms` 保存**最近 10 份**（✅ 已实现），同时 [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) 仍通过 `File.Replace` 在曲目目录旁留下上一版的 `<谱面>.bms.bak`。
  * (B) 由 S-3 自动保存承担多代备份，`.bak` 维持原样。
  * 无论选哪种，都要单独保留**打开时的原稿**（首次保存前的状态）——人们最想回退到的往往就是它。

### S-5. 批量操作缺少确认弹窗

* **现状**
  * 🧰 搜索窗口的 **[删除]** 和 **[更换编号]**、🎛️ 控制面板的 **[批量替换]** 一点击就立即执行。
  * 只有 🎛️ 控制面板的 **[批量删除]** 会先弹窗确认（[`DeleteWavNotesAsync`](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)）。
* **为什么成问题** — 漏点一个轨道开关之类的筛选条件失误，一次就会改掉几百个音符。虽然能撤销，但得**先察觉**才行。
  如果改动的位置在屏幕外，就会不知情地继续编辑，越改越远。
* **修复方向** — 目标超过**一定数量（例如 20 个）**时，询问“将删除 N 个音符 / 修改编号”。
  采用与控制面板相同的做法（`Owner.ConfirmAsync`），若无法弹窗则**不执行**。
  执行后选中被修改的音符并滚动到该位置，方便立刻确认结果。

### S-7. 退出时与混音线程竞态

* **现状** — [`KeySoundPlayer.Dispose`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) 置位 `_isDisposed` 后**只等**混音线程 **300ms**，
  之后不管线程结束与否都执行 `CloseWaveOut()` · 原生缓冲区 `FreeHGlobal` · `_wakeEvent.Dispose()`。
  * 若线程仍在运行，就会**向已释放的缓冲区写入**（`Marshal.Copy`）、用已关闭的句柄调 `waveOut*` 或等待已销毁的事件，引发异常。
  * `CloseWaveOut` 还可能被两个线程同时调用（`_waveOut` 无锁）。
* **为什么成问题** — 仅在关闭窗口且音频驱动返回较慢时偶尔触发。此时保存提示早已走完，文件是安全的。
  但由于是后台线程异常，关闭瞬间**进程会报错崩溃**，而一旦加上 S-1，这就会触发**误报紧急保存**。
* **修复方向** — 一直等到线程**真正结束**。循环最多每次休眠 30ms，很快就能退出。
  若要加超时上限，超时未结束时就**跳过释放**（进程退出时的内存泄漏无害）。
  设备清理只留在混音线程一处，等待事件也只在线程彻底退出后才 `Dispose`。

### S-8. 无意中覆盖外部修改过的文件

* **现状** — 打开文件后完全不检查磁盘上是否被外部修改过（既无修改时间比对也无 `FileSystemWatcher`），保存时无条件覆盖。
* **为什么成问题** — 本编辑器没有界面用于添加曲中变速，文档专门引导用户**用文本编辑器去改**
  （[release_checklist.zh-CN.md §6](../guides/release_checklist.zh-CN.md#6-曲目中途的-bpm-变化) — `#xxx03` → `#xxx08`、[beat_sync_workflow.zh-CN.md](../guides/beat_sync_workflow.zh-CN.md) — `#00002` 第一小节长度）。
  开着编辑器时用文本编辑器改完回来一按 `Ctrl+S`，**文本编辑器里的修改就会悄无声息地消失。**
  虽然 `.bak` 还能留一次，但下一次保存连它也会被覆盖（S-4）。
* **修复方向** — 在打开和保存时记下文件的**修改时间与大小**。保存前若发现不一致，
  询问 **“文件已被外部修改 — 覆盖 / 重新打开（放弃编辑器修改）/ 取消”**。
  若能在窗口重新回到前台（`Activated`）时就提前检查并提醒会更好。
* **绕过方法** — 用文本编辑器修改**之前**先在编辑器里保存；改完**之后**在编辑器里重新打开该文件。

---

## 🥇 详情

### U-1. `Space` 会触发刚点过的按钮

* **现状** — 鼠标点击工具栏按钮或右侧面板复选框后，**键盘焦点会留在那个控件上**。
  之后按 `Space` 会被按钮先截走，**不是播放而是再次点击那个按钮**。
  已在无界面窗口里点 ✏️ 后发送 `Space` 复现——`IsEditMode` 从 `True → False` 切了回去。
* **为什么成问题** — `Space` 是最常用的键。打开 ✏️ 想按 `Space` 听一下的瞬间编辑模式就关掉了；
  点完“切换横向视图”后按 `Space` 画面会翻回去；点完**打开**后会再次弹出文件框，行为难以预料。
* **修复方向** — [`MainWindow.OnKeyDown`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) 是冒泡阶段，按钮会先吃掉事件。
  在窗口上挂载**隧道阶段 `KeyDown` 处理器**，只要焦点不在文本输入框里，就把 `Space` 一律作为播放/停止处理。
  或者给工具栏与面板上的 `Button` · `ToggleButton` · `CheckBox` 加上 `Focusable="False"`（它们本就是纯鼠标控件）。
  这很容易用无界面测试守住——刚才写的那段复现代码本身就是测试。
* **绕过方法** — 右键点击网格空白处后再按 `Space`。

### U-2. 选完画笔后方向键会切走画笔

* **现状** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) 在焦点处于 `ListBox` 内时会把方向键和 `Delete` 交给列表处理。
  右侧面板的键音列表也是 `ListBox`，选完画笔后紧接着按方向键会**上下移动列表 = 换掉画笔**。🎨 调色板同理。
* **为什么成问题** — “选画笔 → 选音符 → 方向键微调”是很常见的一连串操作，结果在中间一步画笔悄悄变了。
  接下来放出的音符就成了**别的类型**，而画面上又看不出端倪（类型只写在文件名里）。
* **修复方向** — **用鼠标**点击键音列表后，选中瞬间把焦点还给网格。
  用键盘浏览列表的需求交给 🎨 调色板即可。

### U-3. 光标在输入框里时 `Ctrl+S` 无效

* **现状** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) 发现焦点在 `TextBox` 内时，会**连 `Ctrl` 组合键一起全部跳过**。
  曲名、曲师、难度框以及 **BPM、小节数等数字框**（内部嵌有 `TextBox`）全都中招。
* **为什么成问题** — “改完 BPM 立刻按 `Ctrl+S`”**什么都不发生还没有任何提示**，极易误以为已经保存了。
* **修复方向** — 把 `Ctrl+S` · `Ctrl+Shift+S` · `Ctrl+O` · `Ctrl+N` 放在 `TextBox` 拦截**之前**处理。
  `Ctrl+Z`/`Y` 与文字撤销重做冲突，像现在这样留给输入框即可。
  数字框（`NumberBox` / `NumericUpDown`）在按 `Enter` 或失去焦点时才提交数值，因此在保存与关闭确认前先把焦点移回网格，**确认提交数值后再**执行保存/退出确认。

### U-4. 播放期间点哪里都会停止

* **现状** — [`OnWindowPointerPressedTunnel`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) 在隧道阶段截获整个窗口的点击，
  只要正在播放就**无条件停止**——点滚动条、滑块、菜单、列表都会停。
* **为什么成问题** — 无法边听边拖滚动条往前看，也无法边听边调倍速或偏移。
  这也是[节拍对齐指南](../guides/beat_sync_workflow.zh-CN.md)不得不专门叮嘱“先调倍速、再按播放”的原因。
* **修复方向** — 把触发停止的点击范围缩窄到**网格与波形之上（`EditorSurface`）**，其中的滚动条也要排除。
  倍速原本就支持播放途中实时修改（`OnPlaybackSpeedChanged` → 80ms 后重启）。

### U-5. 播放失败时没有任何提示

* **现状** — [`PlayFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs) 打不开音频设备时
  会把原因写入 `LastErrorMessage` 并返回 `false`，但**没有任何地方把这个消息显示出来**。
* **为什么成问题** — 若没有音频设备或被其他程序独占，按 `Space` 就毫无反应。用户分不清到底是 U-1、没加载音频，还是设备问题。
* **修复方向** — 加一个把播放失败通知窗口的事件，并通过 [`ConfirmWindow.ShowMessageAsync`](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml.cs) 弹出。
  如果是没加载音频导致无法播放，一句“请先打开 OGG 音频”就够了。

### U-6. 遍历谱面文件夹下全部子目录导致打不开或卡死

* **现状** — [`BmsParser.BuildFileNameIndex`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) 用 `SearchOption.AllDirectories`
  **全部遍历**谱面目录下面的一切子目录。只要遇到哪怕一个无权限目录就会抛出异常。
  已用真实解析器配合带只读禁止子目录的临时文件夹复现出 **`UnauthorizedAccessException` 打开失败**。
  这台电脑上的 `H:\System Volume Information` 也是不可读目录，因此直接放在 `H:\` 根目录下的谱面打不开。
* **为什么成问题** — 人们常把下载的谱面解压到桌面或盘符根目录直接打开。报错信息还是英文路径异常，很难猜出原因。
  若目录下文件很多，在 UI 线程扫完之前**窗口会一直卡死**（`LoadBms` 是同步的）。
* **修复方向** — 改用 `new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 }`，
  并且**延迟到按原路径确实找不到文件时才**构建索引。大多数谱面直接按所写路径就能找到文件，根本无需扫盘。
  [`KeyboardChartReader`](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)（键盘 BMS 导入）也走同一个函数，改一处两处一起修好。

### U-7. 用 `Ctrl+O` 打开新文件后播放和上一首音频都还在

* **现状** — [`LoadBms`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) 既不停止播放，也不清理音频与视频。
* **为什么成问题**
  * 播放中按 `Ctrl+O` → 上一首歌的音频继续响，且**上一首歌的音符编号会去新谱面的键音表里找声音**，发出莫名其妙的杂音。
  * 打开别的曲目后**上一首歌的波形还留在界面上**，小节数也还撑在上一首歌的长度。
* **修复方向** — 在 `LoadBms` 开头调用 `StopPlayback(resetCursor: true)`。
  如果谱面目录里有音频，通过 [`FolderMedia`](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs) 找到后**一并打开或询问用户**（打开文件夹与键盘 BMS 导入已经这样做了）。

---

## 🥈 详情

### U-8. 新建谱面的键音表是空的

* **现状** — 点**新建**开始时 `#WAV` 表是空的。想放 Muse Dash 音符就得把带 UID 名字的 WAV **一个个**选进来。
  但 [`ImportKeysoundsFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs) — **从另一份 Muse Dash 谱面整套导入键音表的代码** — 明明已经写好了，**却没有任何地方调用它**（`HasMuseDashKeysounds` 亦然）。
* **为什么成问题** — 卡在了“新曲目 = 新建 + 打开 OGG”流程（[README](../../README.zh-CN.md)“制作一张谱面的流程”）的第一步。
* **修复方向** — 在编辑菜单加上 **“从其他谱面导入键音表...”** 调用该函数。
  因为会**整体替换掉现有键音表**，若已有音符需要先弹窗确认（与 S-5 同理）。撤销记录里包含键音表，所以按 `Ctrl+Z` 可以还原。

### U-9. 键音文件缺失时列表里看不出来

* **现状** — 键音列表只显示 `#01: 文件名.wav`。文件到底存不存在、指向哪个文件夹一概看不见。
* **为什么成问题** — 搬运谱面时若漏拷了场景 WAV 文件夹，编辑器里只是**不出声却看不出原因**，往往要塞进游戏才发现。
* **修复方向** — 打开时检查一次文件是否存在，缺失项标上 ⚠️，并在提示信息里显示真实路径。
  在 📊 统计窗口的 `(未注册编号)` 旁边加上 **“文件缺失”** 一栏也有同样效果。

### U-10. 搜索窗口的“长按”筛选永远被锁定

* **现状** — [`NoteSearchViewModel`](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs) 用 `NoteType.LongStart/LongEnd` 判断长条音符。
  本编辑器把 Muse Dash 音符**全部读取为 `Normal`**（长按靠文件名识别），所以这个筛选器永远不可能启用。
  反过来，[`IsHoldNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs) 注释里明明写着“供搜索和统计使用”，**却没有被任何地方调用**。
* **为什么成问题** — “只筛出长按来删除/移动/改号”是 Muse Dash 里最实用的筛选条件，却空有按钮被锁死。
* **修复方向** — 将 `isLong` 改为 `_owner.IsHoldNote(note)`，只要存在至少一对配对就解锁筛选。名字也应从“长条”改为 **“长按 · 连打”**。

### U-11. 标签上写着的快捷键 (G) (D) 并不存在

* **现状** — [MainWindow.axaml](../../muse%20dash%20bms%20editer/MainWindow.axaml) 中复选框文字里写着 `(G)` 和 `(D)`，但 `HandleEditorKey` 里根本没写这两个键。
  切换 ✏️ 编辑/选择模式的快捷键也没有。
* **为什么成问题** — 界面上写着用户就会去按，没反应就会怀疑“是不是焦点问题”（再混上 U-1/U-2 更加糊涂）。
  ✏️ 是最频繁切换的开关，却每次都要用鼠标去点，点了还会触发 U-1。
* **修复方向** — `G` = 吸附网格，`D` = 固定垂直位置，`E`（或 `Tab`）= 切换 ✏️。若也能用数字键（`1`=4 · `2`=8 · `3`=12 · `4`=16 · `6`=24 · `8`=32）切网格细分，遇到连音段落会少跑很多鼠标来回。

### U-12. 中键拖动定位按偏移量错位

* **现状** — 波形拖动定位会用 [`AudioSecondsAtRatio`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) 减去偏移，
  但在网格上按中键拖动（[`ScrubFromEditorSurface`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs)）和**跟随播放指针**都没有减偏移。
  时间轴长度公式（`GetTimelineLength`）也和 `TimelineControlBase.GetTimelineHeight` **各自写了一遍相同算式**。
* **为什么成问题** — 只要偏移设了 +50ms，光标就会停在离鼠标几十像素之外的地方。而这偏偏又是调偏移量时最常用的操作，显得格外别扭。
* **修复方向** — 两处都改用控件规则（`AudioRatio` / `AudioSecondsAtRatio`），长度公式也收拢到一处。

### U-13. 后放进去的键音文件必须重启才能出声

* **现状** — [`KeySoundPlayer`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) 按文件路径缓存解码结果，**并且把失败（文件不存在）也缓存成 `null`**。
  就算打开另一张谱面也不会清空这层缓存。
* **为什么成问题** — 变成“没声音 → 把文件放进文件夹 → 还是没声音”，很容易让人误以为放错文件了。
* **修复方向** — 不要缓存失败（下次播放时再尝试），或者打开谱面时清空缓存。

---

## 🥉 详情

### U-14. 设置不会被保存

纵向/横向缩放、横向视图、圆形音符、播放倍速、键音开/关、跟随播放指针、调色板图标大小、窗口尺寸/位置、上次打开的文件夹，
**每次打开应用全退回默认值**。文件里能留下的只有 HEADER 和偏移量。
→ 存进 `%LocalAppData%\muse dash bms editer\settings.json` 并在启动时读取（✅ 已实现）。与 🛡️ S-3 自动保存目录同处一地。

### U-15. 没有最近文件和拖放打开

每次都要靠文件对话框现找，而制谱工具大部分时间都是在接着之前的进度做。
→ 增加 **文件 → 最近文件** 列表（随 U-14 设置一起保存）与窗口拖放：`.bms` → 打开 · 文件夹 → 打开文件夹 · `.ogg` → 音频 · `.wav` → 添加键音。

### U-16. 无法调低键音音量，且停止播放后仍在响

键音只有 🔊/🔇。和背景音混在一起时，键音太大或太小都调不了。
而且点停止时从不调用 [`KeySoundPlayer.StopAll`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)，**已经响起来的键音会一直放完**（只在测试里调用过）。
→ 右侧面板加键音音量滑块（混音器里做一次乘法），并在 `StopPlayback` 中调用 `StopAll()`。

### U-17. 纵向缩放只有两倍范围

纵向缩放滑块只有 **10~16**（原本为了看清音符图片从 4~8 上调过）。既难以在一屏内看清全曲走向，也难以把 192 分割充分拉宽。也没有 `Ctrl+滚轮` 缩放。
→ 放宽范围（例如 1~32），并在网格上支持以鼠标位置为中心 `Ctrl+滚轮` 缩放。

### U-18. 零碎细节

| 问题 | 位置 | 修复方向 |
|:---|:---|:---|
| 右侧面板 **[添加键音]** 每次只能选一个 `.wav`（🎨 调色板支持多选，OGG 键音本身也已可播放） | [`MainWindow.OnAddWavClick`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) | `AllowMultiple = true`，筛选加上 `*.ogg` |
| ✅ ~~📊 统计 · 🎛️ 控制面板按 `Esc` 不关闭~~（已在 `10d0e0e` 为两窗口加上 `OnKeyDown`） | `NoteStatsWindow` · `ControlPanelWindow` | — |
| 同一格**用相同键音**再点一次也会压入撤销历史并标上 `*` | [`PlaceNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) | 键音相同则只发声、不记历史 |
| 🧰 搜索窗口小节范围为 `0~999` — 解析器支持四位数小节 | [`NoteSearchWindow.axaml`](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml) | 上限对齐 `MeasureCount` |
| 键音按钮在**关闭状态下还写着“🔇 关闭键音”**，让人分不清现在是开还是关 | [`KeySoundToggleText`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs) | 改为显示当前状态：“🔊 键音已开” / “🔇 键音已关” |

---

## 📌 其他文档中已记录的内容

下列事项已写在别处，这里只做索引。

| 内容 | 位置 |
|:---|:---|
| 在网格中区分绘制爱心、障碍物、幽灵 | [authoring_time.zh-CN.md A-2](authoring_time.zh-CN.md) · [note_circle_icon.zh-CN.md](../plans/note_circle_icon.zh-CN.md) |
| 拖动一次完成放置长按起点到终点 | [authoring_time.zh-CN.md A-3](authoring_time.zh-CN.md) |
| 剪贴板（`Ctrl+C/X/V`）· 镜像 · 轨道旋转 | [authoring_time.zh-CN.md B-2](authoring_time.zh-CN.md) |
| A-B 区间循环播放 | [authoring_time.zh-CN.md B-3](authoring_time.zh-CN.md) |
| 用鼠标拖动移动音符 | [authoring_time.zh-CN.md B-4](authoring_time.zh-CN.md) |
| 键盘输入 · 实时录制 | [authoring_time.zh-CN.md B-5](authoring_time.zh-CN.md) |
| 同一小节、通道两行 → 保存时音符丢失 | [muse_dash_specialization.zh-CN.md §2-2](../plans/muse_dash_specialization.zh-CN.md#2-2--制定此计划时发现的-bug与长按无关) |
| 视频超出面板边界 | [known_issues.zh-CN.md 25-2](known_issues.zh-CN.md#-25-2-视频超出-scrollviewer-边界) |

---

## 🔧 附录 — 使用者无法直接看到的发现

同一次检查中在代码层面的发现。眼下不会直接造成使用不便，但会在后续叠加功能时拖后腿。

| 发现 | 位置 | 为何需要留意 |
|:---|:---|:---|
| ✅ (`b253759`) 播放时**每秒重绘整张网格 30 次**（光标和网格共用同一个控件） | [`TimelineControlBase`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) `AffectsRender` 中的 `PlaybackPositionSeconds` | 不再采用曾回退的视口裁剪（→ [known_issues D](known_issues.zh-CN.md#-d-视口裁剪)），只需**把光标拆进一层薄叠加控件**就能在不惊动渲染结果的前提下消除开销 |
| ✅ HEADER 同步 — `PullHeaderFromChart` / `CopyHeaderTo` 一致往返 TITLE · ARTIST · GENRE · LEVEL · BPM · PLAYER · RANK · AudioOffsetMs（`BmsWriter.Write` 保持 7 个参数） | [`MainWindowViewModel.FileIO.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) · [`BmsWriter.cs`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) | `v0.2.x` 起已消除撤销/保存不一致 |
| 撤销靠比较**动作名称字符串**（如 `"导入键盘 BMS"`）决定是否恢复整份文档；每次编辑都克隆整份文档 | [`MainWindowViewModel.History.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs) | 一旦改名就会静默失效。在快照上加一个“恢复整份文档”标志即可同时解决两件事 |
| ✅ (`b253759`) 撤销小节复制后恢复的不是原选中音符而是**空选区** | [`CopyNotesByMeasureOffset`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) — 先改选区再记历史 | 调换两行顺序即可 |
| 测试包版本偏旧（`Microsoft.NET.Test.Sdk` 17.3.3 · `xunit` 2.4.2）。*（后来在 v0.2.x 大幅扩充了 WAV 解码器、恢复、渲染与审计测试，目前 554 个通过，仅剩小节复制 UI E2E 等少数项目）* | [测试 csproj](../../muse%20dash%20bms%20editer.Tests/muse%20dash%20bms%20editer.Tests.csproj) | |
| 陈旧表述 — plans 文档的旧说法 *（旧 `win-x64.pubxml` 已在 v0.2.3 删除，代码注释曾指向不存在的 `hold_pairing_spec.md` · `game_profiles.md` 也已在 v0.2.4 改为真实文档链接）* | [personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml) · [muse_dash_specialization.zh-CN.md §7](../plans/muse_dash_specialization.zh-CN.md) | |

---

## 🗺️ 建议顺序

1. **🛡️ S-3 · S-1 · S-2 打包一起做** — 建立自动保存目录，让异常处理器调用它的紧急保存函数，日志也写到里面。约一两天。**仅这一项就能保住 4 小时的劳动成果。**
2. **🛡️ S-8 · S-5** — 两个都很小，都能堵住“悄无声息丢失改动”的漏洞。只要文档还建议用户用文本编辑器，S-8 就不可或缺。
3. **🛡️ S-7 · S-4** — 加了 S-1 就紧接着做 S-7（防止误触发紧急保存）。
4. **U-1 · U-2 · U-3 一次性处理** — 三个都是“按键跑到别处去了”，且都在 [`MainWindow.axaml.cs`](../../muse%20dash%20bms%20editer/MainWindow.axaml.cs) 这一个文件里，也很容易用无界面测试锁死。
5. **U-4 · U-5 · U-7 · U-16** — 播放侧。同样很小，每天都会碰到。
6. **U-6 · U-13 · U-9** — 打开文件与键音文件侧。
7. **U-8 · U-10 · U-11** — 只需接通现成代码或绑定按键，投入产出比最高。
