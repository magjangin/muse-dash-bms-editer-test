[한국어](../../docs/architecture/code_explanation.md) · [English](../../docs-en/architecture/code_explanation.md) · [日本語](code_explanation.md) · [简体中文](../../docs-zh-CN/architecture/code_explanation.md)

> このドキュメントは韓国語版の翻訳です。

# コード説明書 (Code Explanation)

このドキュメントは、エディタを構成する各ソースファイルの役割と、ファイル間でデータがどのように流れるかを説明します。
ファイルを新しく作成または削除した場合は、この表もあわせて更新してください。

---

## 🧭 0. 一目でわかる流れ

```
開く      BmsParser ──> BmsChart (ノーツ · 保存行 · キー音表 · BPM 変化 · 小節長)
                          │
                          ▼
編集      グリッドクリック · 検索ウィンドウ · コントロールパネル ──> MainWindowViewModel の編集メソッド
                          │
                          ▼  すべての編集が NotifyNotesChanged の 1 か所を通る
          ├─ EditHistory        元に戻す履歴を記録 (ドキュメント丸ごとスナップショット)
          ├─ HoldPairingEngine  ホールド · 連打ペアを再計算 (muse_dash プロファイル)
          └─ 画面更新            グリッド · 統計 · コントロールパネル

描画      ChartTimeline (小節位置 <-> 秒) ──> NoteGridControl · OggWaveformControl

保存      BmsWriter ──> SafeFileWriter (元のエンコーディング維持 · 一時ファイル経由で置換 · .bak)

読み込み  KeyboardChartReader ──> LanePlanner ──> DownmixEngine ──> ドキュメント丸ごと置換 (元に戻す 1 回分)
```

---

## 📂 1. Models (データモデル)

| ファイル名 | 役割およびコア構造 |
| :--- | :--- |
| **[BmsChart.cs](../../muse%20dash%20bms%20editer/Models/BmsChart.cs)** | ドキュメント全体のコンテナです。ヘッダー (`Header`)、ノーツ (`Notes`)、キー音表 (`WavTable`)、拡張 BPM 表 (`BpmTable`)、小節長倍率 (`MeasureLengths`)、BPM 変化 (`BpmChanges`)、編集しない原文行 (`PreservedLines`)、条件ブロックの有無 (`HasConditionalBlocks`) を保持します。コレクションの差し替えは `ReplaceContentWith` / `Clear` の 1 か所のみで行います。 |
| **[BmsHeader.cs](../../muse%20dash%20bms%20editer/Models/BmsHeader.cs)** | タイトル · アーティスト · ジャンル · 基本 BPM · `#PLAYER` (ファイル値 1/2/3) · `#RANK` · レベル · 音源オフセット (`AudioOffsetMs`、エディタ専用 `#BMSEDITER_OFFSET`) です。拡張ヘッダーはここに入れず保存行として保持します。 |
| **[BmsNote.cs](../../muse%20dash%20bms%20editer/Models/BmsNote.cs)** | ノーツ 1 個を表します。小節 (`Measure`)、レーン (`LaneId`)、小節内位置 (`Position`、0.0～1.0)、キー音番号 (`WavKey`)、条件分岐 (`BranchId`、0 は条件外)、原文行番号 (`SourceLineOrder`) を持ちます。パーサーは `Type` を常に `Normal` にします — ホールドはノーツを書き換えて作るのではなく、ペア検査が載せる派生情報です。グリッド・検索がやり取りする引数 (`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`, `NoteMoveDirection`, `NoteSelectionSource`) もここにあります。 |
| **[BpmChange.cs](../../muse%20dash%20bms%20editer/Models/BpmChange.cs)** | 曲途中の BPM 変化 1 件（小節、小節内位置、新しい BPM）です。`#xxx03` と `#xxx08` のどちらから来ても同じ形で扱います。 |
| **[BmsRawLine.cs](../../muse%20dash%20bms%20editer/Models/BmsRawLine.cs)** | エディタが解釈せずそのまま書き戻す原文行（BGM、BPM 変化、2P チャンネル、拡張ヘッダー、コメント、条件制御行など）です。元の行順 (`Order`)、条件分岐 (`BranchId`)、制御行かどうか (`IsControlFlow`) を追跡します。 |
| **[BmsWavItem.cs](../../muse%20dash%20bms%20editer/Models/BmsWavItem.cs)** | キー音一覧の 1 行です。再生用の実パス (`FilePath`)、ファイルに書かれていた文字列 (`SourceText`)、サブフォルダから同名ファイルを見つけて補ったか (`IsPathGuessed`) を分けて持ち、推測したパスを保存ファイルに書き込まないようにします。 |
| **[LaneDefinition.cs](../../muse%20dash%20bms%20editer/Models/LaneDefinition.cs)** | グリッドに表示するレーン一覧です。デフォルトは `16 · 11 · 12 · 13 · 14 · 15 · 18` です。Muse Dash が読むチャンネルは `13 · 14 · 15 · 18` のみで、残りは鍵盤エディタ時代のレーンが残っているものです。 |
| **[GameProfile.cs](../../muse%20dash%20bms%20editer/Models/GameProfile.cs)** | ゲーム 1 つ分のルールです。ホールドペアルール (`HoldRule` — 種類、チャンネル、始点/終点の判別方法 `HoldRoleRule`、ペア方式 `HoldPairingPolicy`、範囲 `HoldScope`)、UID で種類を決める表 (`UidTable`)、ダウンミックス用画面配置 (`DownmixLayout`)、ルールの確認水準 (`ProfileVerification`) を保持します。値は `Profiles/*.json` から読み込みます。 |
| **[HoldModels.cs](../../muse%20dash%20bms%20editer/Models/HoldModels.cs)** | ペア検査結果です。ペア 1 件 (`HoldLink` — 頭・尻尾ノーツを参照するのみ)、診断 1 行 (`HoldDiagnostic` — 孤立始点/終点、順序反転など)、両者をまとめた `HoldPairingResult` です。 |
| **[WavSearch.cs](../../muse%20dash%20bms%20editer/Models/WavSearch.cs)** | キー音ファイル名整理 (`CleanName`, `DisplayName`)、シーンラベル (`SceneLabel`)、特徴抽出 (`Traits`)、スペース区切り・初声検索マッチング (`Matches`) ヘルパーです。 |

---

## ⚙️ 2. Services (エンジン)

### 2-1. ファイル読み込み · 書き込み

| ファイル名 | 役割およびコア技術 |
| :--- | :--- |
| **[BmsParser.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.cs)** | BMS ファイルを `BmsChart` として読み込みます。バイト列で 1 回だけ読み、BOM → UTF-8 (厳格) → CP932/CP949 の順でエンコーディングを判別します（`#WAV` ファイル名がフォルダに実在するかが最優先の根拠）。2 桁/3 桁キー音配置を見分け、編集レーン以外の行は原文保存行として残しつつ、`#xxx02`・`#xxx03`・`#xxx08` は時間軸用に別途読み込みます。条件制御行は `BranchTracker` が追跡して行ごとに分岐番号を付けます（`#IF`～`#ENDIF`、`#SWITCH` 内では `#CASE` ごとに前の分岐を閉じて新分岐を開始）。ダウンミキサーが同じエンコーディング判別を使えるよう `ReadLinesForAnalysis` を公開しています。 |
| **[BmsParser.Headers.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Headers.cs)** | 第 1 段階のヘッダー読み込み (`HeaderReader`)。条件ブロック分岐内のヘッダーは原文をその場に残し (`BmsRawLine.Wav`)、画面・再生にはブロック外の値 → なければ最初の分岐の値を使います（v0.2.20）。 |
| **[BmsParser.MediaPaths.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.MediaPaths.cs)** | キー音パスの解決。譜面 1 つを開く間に使うファイル確認窓口 (`MediaLookup`) がフォルダ一覧を 1 回だけ読んで `File.Exists` 往復を減らし（v0.2.27）、記載位置になければサブフォルダ名インデックスから探します。 |
| **[BmsWriter.cs](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)** | ドキュメントを BMS テキストとして書き出します。値が空のヘッダーは書かず、保存したヘッダーと `#WAV`（重複番号は最後の 1 件）を書いた後、データ行を出力します。条件外の行は小節 →（原文行、レーン順）で並べ、条件ブロックは原文順のまま **塊ごと** 出力して条件外の行が `#IF`～`#ENDIF` の間に割り込まないようにします (`GroupConditionalBlocks`)。小節内位置は分母の最小公倍数（最大 1920）で分割し、最小公倍数が 1920 を超える場合は丸めずに上限内に収まるノーツ同士をまとめて同じ小節・チャンネルの複数行に分けて書きます (`SplitByResolution`)。また同じ小節・レーン・位置にノーツが複数ある場合も上書きせず複数の `#MMMCC:` 行に分割します。 |
| **[SafeFileWriter.cs](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs)** | 同じフォルダの一時ファイルに最後まで書ききった後にのみ元ファイルと置き換えます (`File.Replace`)。直前の内容は `.bak` として残り、`Replace` が使えないドライブでは `Move(overwrite)` にフォールバックします。アンチウイルスやクラウド同期 (OneDrive) による一時的なロックに備えて最大 3 回リトライし、`.bak`・元ファイルの `ReadOnly` 属性を自動解除します（v0.1.9）。保存後、同フォルダに残った 1 時間超の `<譜面>.<32桁>.tmp`（保存中の電源断の痕跡）だけを片付けます（`CleanStaleTempFiles`、v0.1.8）。 |
| **[FolderMedia.cs](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs)** | 曲フォルダから譜面 · 音源 (OGG) · 映像を選ぶルールです。フォルダ名と同名のファイルがあればそれ、なければ名前順の先頭を使います。フォルダを開く機能と鍵盤 BMS 読み込みで共有します。 |
| **[WavKey.cs](../../muse%20dash%20bms%20editer/Services/WavKey.cs)** | base-36 キー音番号 (`01`～`ZZ`, `001`～`ZZZ`) のパース・書式・桁数ルールを 1 か所にまとめます。 |
| **[FileAssociation.cs](../../muse%20dash%20bms%20editer/Services/FileAssociation.cs)** | `.bms` · `.bme` · `.bml` 拡張子を現ユーザーレジストリ (`HKCU\Software\Classes`) に登録/解除します。`Unregister()` はこのエディタが登録した関連付けのみ削除します（他プログラムへ変更済みの拡張子には触れません）。`RepairIfStale()` は起動時に **登録された exe が消えている場合のみ** 現在の exe で上書きし、更新で切れた関連付けを復旧します。 |
| **[ShellNotify.cs](../../muse%20dash%20bms%20editer/Services/ShellNotify.cs)** | ファイル保存時に Windows エクスプローラーへ `SHChangeNotify` (`FileChanged`) で通知します。 |
| **[NoteIconImage.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImage.cs)** | `NoteIcons.cs` から切り出した画像整形（影除去・余白トリミング・ハンマー柄の除去と垂直化）です。純粋なピクセル計算のためカタログと分けています。 |
| **[NoteIcons.cs](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs)** | `#WAV` ファイル名先頭 6 桁 UID に対応するノーツアイコン (`note_icons/<UID>.png`) を読み込み（ディスク/ピクセル処理はロック外で実行）、影除去・余白トリミング後にキャッシュします。速度 2・3 (`yy`) も速度 1 アイコン・方向・倍率へマッピングし、速度別画像がなければ速度 1 ビットマップを **共有** します（解放時に重複を除外して 1 回のみ `Dispose`）。シーン切り替え (`0004yy`) には方向を付けません。 |
| **[NoteIconImporter.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImporter.cs)** | Spine Support Tool レンダーフォルダからゲームノーツ・ボス・ハート・音符・シーン切り替え PNG を探し、`%LOCALAPPDATA%\muse dash bms editer\note_icons` へ UID 名でコピーします。 |
| **[NoteSpeed.cs](../../muse%20dash%20bms%20editer/Services/NoteSpeed.cs)** | Muse Dash ノーツの速度 (1～3) 判別および変換ルール (`NoteSpeed`) を保持します。 |
| **[SceneSwap.cs](../../muse%20dash%20bms%20editer/Services/SceneSwap.cs)** | `SceneUid.Of`（ファイル名先頭 6 桁 UID 抽出、`NoteIcons.UidOf`·`WavSearch` と共用）、区間のシーン・速度変更 (`SceneWavResolver`)、開始/復帰シーン切り替えノーツ (`0004xx`) の計算を担当します。 |
| **[AppSettings.cs](../../muse%20dash%20bms%20editer/Services/AppSettings.cs)** | 起動ごとに初期化されると困る値（ズーム・表示方向・丸ノーツ形状・`ShowNoteSpeed`・再生速度・キー音音量・ウィンドウ位置・最近使ったファイル 10 件）を `%LocalAppData%\muse dash bms editer\settings.json` に保存します。スキーマバージョン・範囲補正 (`Sanitize`)・破損バックアップ (`.corrupt.bak`) に対応し、実アプリでのみ動作して (`EnableDesktopServices`) ヘッドレステストには触れません。未知のフィールドは `UnknownFields` (`[JsonExtensionData]`) で保持してそのまま書き戻し、スキーマ番号を下げないため **バージョンを行き来しても設定が消えません**。1 日過ぎた `settings.json.*.tmp` は読み込み時に掃除します（v0.1.8）。 |
| **[AutoSaveStore.cs](../../muse%20dash%20bms%20editer/Services/AutoSaveStore.cs)** | `%LocalAppData%\muse dash bms editer\` 配下にセッション別自動保存 (`autosave\`、最新 5 件、`session.lock` 保護) と保存前バックアップ (`backups\`、最新 10 世代 + `original.bms`) をアトミックに記録・復旧・整理します。`meta.json` が欠損・破損していても譜面があれば「無題」・ノーツ数不明 (-1) として復旧候補に挙げ、譜面もロックもない 1 日超の空フォルダを掃除します（v0.1.8）。 |
| **[CrashLog.cs](../../muse%20dash%20bms%20editer/Services/CrashLog.cs)** | 未処理例外を `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss-fff.log` へスレッドセーフに記録し、最新 20 件のみ保持します。 |

### 2-2. 時間軸 · 元に戻す

| ファイル名 | 役割およびコア技術 |
| :--- | :--- |
| **[ChartTimeline.cs](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs)** | **「小節位置 ↔ 秒」の変換を担う唯一の場所**です。基本式は `tick × 240 / bpm` で、小節長倍率 (`#xxx02`) と BPM 変化 (`#xxx03`/`#xxx08`) を小節境界ごとに累積しておきます。グリッド線・ノーツ・クリック・再生・キー音がすべてここに問い合わせます。→ [bpm_sync_principles.md](bpm_sync_principles.md) |
| **[EditHistory.cs](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)** | 元に戻す / やり直しスタックです。編集直後のドキュメントを丸ごと複製したスナップショット (`EditSnapshot`) を最大 100 件積み、全スナップショットの合計ノーツ数が `MaxTotalNotes` (60 万) を超えると古いものから破棄します（最低 `MinDepth` 10 件は維持）。コマンドごとに逆演算を書かないため、取りこぼす編集経路がありません。 |

### 2-3. オーディオ

| ファイル名 | 役割およびコア技術 |
| :--- | :--- |
| **[OggDecoder.cs](../../muse%20dash%20bms%20editer/Services/OggDecoder.cs)** | 背景音楽 (OGG) を NVorbis で 1 回だけ PCM16 にデコードします。再生と波形が同じ結果を共有します。デコーダが想定より多く/少なく出力しても配列を調整し、長さを実サンプル数で再設定します。 |
| **[OggAudioPlayer.cs](../../muse%20dash%20bms%20editer/Services/OggAudioPlayer.cs)** | `winmm.dll` の `waveOut` を `[LibraryImport]` で直接呼んで再生します。再生速度はデバイスのサンプルレートを変えて実装しているため音程も一緒に下がります。再生位置は壁時計ではなくデバイスへ問い合わせます (`GetPlayedSeconds`)。 |
| **[OggPeakLoader.cs](../../muse%20dash%20bms%20editer/Services/OggPeakLoader.cs)** | 波形バー（1 秒あたり 80 本、32～100,000 本）とオンセットを生成します。オンセットは画面に描かず ⚡ オフセット自動合わせ (`TryDetectAudioOffsetMs`) のみに使います。「バケット i = i × 長さ ÷ 個数の時点」というルール (`GetBucketRatio` / `GetBucketRange`) をここ 1 か所に置きます。 |
| **[IbmscBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/IbmscBpmDetector.cs)** | iBMSC MD の自動 BPM 計測を数値が一致するよう移植したものです。原本との違いは範囲 (60～199.99) と 0.01 刻みだけで、cos のみを使うスコア式の限界（位相がずれるとおかしな BPM、信頼できない小数点）もそのままです。 |
| **[PreciseBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/PreciseBpmDetector.cs)** | 小数点まで測る BPM 計測です。5 帯域アタック曲線 (`BuildOnsetCurve`, 5ms 刻み) に対して複素指数内積の大きさ + 2・4 倍拍の重み付けを使います。アタック曲線は `GridFitAdvisor` と共有します。 |
| **[GridFitAdvisor.cs](../../muse%20dash%20bms%20editer/Services/GridFitAdvisor.cs)** | 「波形で合わせてよいか / 音で聴くべきか」を判定します。8 小節区間ごとにアタックが 16 分グリッドの片側に寄っているかを見、25ms 以上同じ側へずれた区間が 3 つ以上続くと `Listen` にします。数値はあえて表示しません。 |
| **[KeySoundPlayer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)** | キー音ミキサーです。事前に展開した PCM を独自の `waveOut` ストリーム（44.1kHz ステレオ、約 23ms バッファ 3 個、最大 64 ボイス）へ加算出力するため、和音や長いキー音が途切れません。デバイスエラー時は自動で開き直し、デコード失敗ファイルのみ Win32 `PlaySound` へフォールバックします。デコード失敗（ロック中・破損ファイル）は永久キャッシュせず 2 秒後に再試行します（v0.1.8）。 |
| **[AudioOutput.cs](../../muse%20dash%20bms%20editer/Services/AudioOutput.cs)** | デバイスへの音声出力を丸ごとオフにするスイッチです。テストと自動実行用であり、アプリ画面にはありません。 |
| **[StallDetector.cs](../../muse%20dash%20bms%20editer/Services/StallDetector.cs)** | オーディオデバイスがエラーを出さずに停止したことを経過時間で検知します。キー音ミキサー (1 秒) と背景音再生 (3 秒) が共用します（v0.2.29）。 |
| **[WavDecoder.cs](../../muse%20dash%20bms%20editer/Services/WavDecoder.cs)** | キー音 WAV (8/16/24/32bit PCM、IEEE Float、`WAVE_FORMAT_EXTENSIBLE`) と OGG を 44.1kHz 16bit ステレオへ展開し、線形補間でリサンプリングします。 |

### 2-4. ホールドペア (`Services/Holds/`)

| ファイル名 | 役割およびコア技術 |
| :--- | :--- |
| **[GameProfileCatalog.cs](../../muse%20dash%20bms%20editer/Services/Holds/GameProfileCatalog.cs)** | exe に埋め込んだ `Profiles/*.json` を読み込み、exe 横の `profiles` フォルダがあれば同じ ID を上書きします。ルールが欠けたプロファイルは読み込み時に拒否します。譜面パスのフォルダ名からゲームを推定します (`DetectFromPath`、ダウンミキサーが使用)。 |
| **[HoldPairingEngine.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPairingEngine.cs)** | ルールごとに対象ノーツを選び、`(条件分岐, レーン)` でまとめて時刻順に並べてからペア方式を適用します。`Chart.Notes` には触れず編集ごとに全体を再計算します。 |
| **[HoldRoleClassifier.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | ノーツ 1 つが始点・終点・ペア列要素のどれかを判別します（キー音値 / ファイル名キーワード / ファイル名 UID / ファイル名ベース名）。Muse Dash UID は `UidTypeResolver` が **先頭 4 桁 → 3～4 桁目** の順に読みます（ハート `0002xx` がホールド扱いされないように）。 |
| **[HoldPolicies.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPolicies.cs)** | ゲーム MOD から移植した 5 種類のペア方式 (`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`) と診断文言です。Muse Dash は `Alternate`（同チャンネルで奇数=始点、偶数=終点）です。 |

### 2-5. 鍵盤 BMS ダウンミックス (`Services/Downmix/`)

→ 使い方とルールは [keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md)

| ファイル名 | 役割およびコア技術 |
| :--- | :--- |
| **[KeyboardChart.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChart.cs)** | 鍵盤譜面から読み取ったノーツ (`KeyboardNote` — チャンネル、位置、通常/ロング始点/ロング終点) と譜面サマリー (`KeyboardChart`) です。 |
| **[KeyboardChartReader.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)** | 1P 鍵盤チャンネル (`16 11 12 13 14 15 18 19`) を読み込みます。2P · `51～59` · `#LNOBJ` は読まず、ゲームプロファイルがあればそのゲームがノーツとして読まないチャンネルも捨てます。ロングノーツはプロファイルのペアルール (`HoldPairingEngine`) を借りて始点・終点ノーツとして印を付けます。 |
| **[LanePlanner.cs](../../muse%20dash%20bms%20editer/Services/Downmix/LanePlanner.cs)** | チャンネルごとに地上・空中・交互を決めます。チャンネル番号での推測 → ゲーム画面配置 (`DownmixLayout`) による上書き → 地上比率が 45～55% 外なら重い方のレーンを交互へ回す、の 3 段階です。 |
| **[DownmixEngine.cs](../../muse%20dash%20bms%20editer/Services/Downmix/DownmixEngine.cs)** | ノーツを地上 (`13`)・空中 (`14`) に置きます。枠が埋まっていれば反対レーンへ移し、両方埋まっているかホールド通過中なら捨てます。ホールドの始点・終点は同じレーンに置いてペア順がずれないようにします。結果画面用の数値 (`DownmixReport`) も作成します。 |
| **[MuseDashKeyResolver.cs](../../muse%20dash%20bms%20editer/Services/Downmix/MuseDashKeyResolver.cs)** | 変換されたノーツに付けるキー音番号を用意します。読み込みでは `CreateDefinitions` で空き番号にシーン 1 のノーツ定義 6 個を新規登録します。`Resolve`（既存のキー音表から探す）は現在 `HasMuseDashKeysounds` とテストでのみ使用します。 |

---

## 🎮 3. Profiles (ゲームルール JSON、exe に内蔵)

| ファイル名 | 使用箇所 |
| :--- | :--- |
| **[muse_dash.json](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json)** | **エディタのホールド・連打ペア検査が使う唯一のプロファイル**です (`MainWindowViewModel.Holds`)。UID 表と `Alternate` ルールが入っています。 |
| [startrail.json](../../muse%20dash%20bms%20editer/Profiles/startrail.json) · [gunvolt.json](../../muse%20dash%20bms%20editer/Profiles/gunvolt.json) · [stargazer.json](../../muse%20dash%20bms%20editer/Profiles/stargazer.json) · [deflate.json](../../muse%20dash%20bms%20editer/Profiles/deflate.json) · [unbeatable.json](../../muse%20dash%20bms%20editer/Profiles/unbeatable.json) | **鍵盤 BMS 読み込みが元譜面を読むときのみ**使います。ロングノーツルールと根拠コード (`source`) が入っており、上記 5 種すべてに画面配置 (`downmix`) が含まれています。 |

---

## 🖥️ 4. ViewModels (MVVM ビューモデル)

`MainWindowViewModel` は partial ファイル 13 個に分かれています。

| ファイル名 | 役割および特徴 |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs)** | 中心です。ヘッダー・グリッド設定バインディング、時間軸 (`Timeline`)、小節数（音源と譜面の大きい方を下限）、音源オフセットと自動合わせ (`TryDetectAudioOffsetMs`)、変更フラグ (`IsDirty`) とタイトルバー、`Dispose` を担います。 |
| **[MainWindowViewModel.Editing.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | ノーツ配置・削除・移動（1 つでも動かせなければ全部元の位置）・小節複製・キー音一括置換・選択です。**すべての編集が `NotifyNotesChanged` を通り**、ここで元に戻す履歴とホールドペア再計算が同時に動きます。 |
| **[MainWindowViewModel.Editing.Extended.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.Extended.cs)** | 全選択 (`Ctrl+A`)・切り取り (`Ctrl+X`)・コピー (`Ctrl+C`)・カーソル位置貼り付け (`Ctrl+V`)・左右反転 (`Ctrl+M`)・現在グリッド整列 (`Ctrl+Q`)、およびドラッグ編集を 1 回の元に戻す単位にまとめる編集バッチ (`Begin/CommitNoteEditBatch`) です。 |
| **[MainWindowViewModel.History.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs)** | 元に戻す / やり直しコマンドとスナップショット取得・復元です。ノーツ・キー音表・選択を保持し、鍵盤 BMS 読み込みを元に戻すときだけヘッダー・保存行までドキュメント全体を復元します。 |
| **[MainWindowViewModel.Holds.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | `muse_dash` プロファイルでペアを再計算し (`RecomputeHolds`)、グリッドへ線胴体 (`HoldLinks`)・警告ノーツ (`HoldProblemNotes`)・ステータスバー要約・検査器リストを提供します。 |
| **[MainWindowViewModel.Loop.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 区間リピート (A-B) です（rhythm bms editer から移植）。区間は秒ではなく **小節位置** (`LoopStartPosition`/`LoopEndPosition`、未設定時は `NaN`) で保持するため BPM・オフセットを変えても同じ小節を指します。カーソル → 小節は `PlaybackPositionSeconds + AudioOffsetSeconds` です（貼り付けと同じ式）。再生側は `TryGetLoopSeconds`（音源時刻、音源末尾で切り詰め）・`ShouldWrapLoop`・`LoopPlayStart` を `Playback` から呼びます。ファイルへは保存せず `ResetDocumentState` で消去します。 |
| **[MainWindowViewModel.Playback.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | 再生 / 停止、スクラブ（ドラッグ中はカーソルのみ、離したときに 1 回再生）、16ms タイマーでデバイス再生位置を読み取ってカーソルを動かし、その区間のノーツキー音を二分探索で見つけて鳴らします。鳴らす区間は `KeySoundWindow` が決め、デバイス位置が後ろへ飛んだらリセットし、タイマー遅延時は直近 0.25 秒だけを鳴らして一斉発音を防ぎます。 |
| **[MainWindowViewModel.FileIO.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | BMS 開く / 保存（元エンコーディングに収まらない文字があれば UTF-8 へフォールバックして通知）、OGG 非同期ロード（失敗しても既存音源を維持）、映像連携、新規作成です。ヘッダーを画面へ反映する `PullHeaderFromChart` と逆向きの `CopyHeaderTo` があります。 |
| **[MainWindowViewModel.Downmix.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs)** | 鍵盤 BMS 読み込みです。条件ブロック譜面は拒否し、ノーツ定義を作成して上書き確認後にドキュメント丸ごと差し替え（元に戻す 1 回分）、元フォルダの音源・映像も一緒に開きます。結果ウィンドウ文言 (`DescribeDownmixReport`) も作成します。 |
| **[MainWindowViewModel.AutoSave.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.AutoSave.cs)** | 定期自動保存タイマー、緊急保存 (`EmergencySave`)、復旧 (`RecoverAutoSave`)、外部変更検知 (`HasExternalChange` / `ShouldNotifyExternalChange`)、設定適用・保存を担当します。 |
| **[MainWindowViewModel.Scenes.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Scenes.cs)** | 区間シーン変更 (`ConvertSectionToScene`) です。小節範囲内のノーツを選択したシーンの同じキー音へ置換し、開始・復帰シーン切り替えノーツを挿入します（新しい `#WAV` が増えても元に戻す 1 回分）。 |
| **[MainWindowViewModel.Speed.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Speed.cs)** | ノーツ速度一括変更 (`ConvertNotesToSpeed`) です。選択ノーツを対象速度 (1～3) のキー音に置換し、必要なら `#WAV` 定義を追加します（元に戻す 1 回分）。 |
| **[ControlPanelViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)** | 🎛️ コントロールパネルです。`NoteStatsViewModel` の集計を引き継ぎ、選んだレーン・キー音行のノーツをグリッド上で選択してその場所へスクロールし、プレビュー・番号一括置換・確認後一括削除を行います。 |
| **[NoteStatsViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteStatsViewModel.cs)** | 📊 統計ウィンドウ（閲覧専用）です。実際に使われたレーン・キー音別ノーツ数を 1 回のループで数えます。集計ルールはここ 1 か所だけです。 |
| **[NoteSearchViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 検索 / 削除 / 置換ウィンドウです。小節範囲・キー音番号範囲・レーン・選択状態でノーツを検索し、選択・削除・番号変更・小節移動コピーを行います。 |
| **[WavPaletteViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 キー音パレットウィンドウです。メインビューモデルの `SelectedWavItem` をそのまま読み書きし、サイドバー一覧と常に同じブラシを指します。検索語フィルタと表示サイズ 4 段階があります。 |
| **[WavTraitFilter.cs](../../muse%20dash%20bms%20editer/ViewModels/WavTraitFilter.cs)** | 🎨 パレットと 🎛️ コントロールパネルが共用するドロップダウンフィルタ 4 つ（シーン・種類・位置・スピード）です。 |
| **[OwnerObservingViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | 補助ウィンドウビューモデルの基底クラスです。メインビューモデル購読とウィンドウを閉じるときの購読解除をペアで管理します。 |
| **[BulkObservableCollection.cs](../../muse%20dash%20bms%20editer/ViewModels/BulkObservableCollection.cs)** | 項目を丸ごと差し替えて通知を 1 回 (`Reset`) だけ出すコレクションです。譜面を開く際にキー音数だけ再集計が走るのを防ぎます。 |

---

## 🎨 5. Views & Controls (画面)

| ファイル名 | 役割および描画メカニズム |
| :--- | :--- |
| **[MainWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml)** | 最上位ウィンドウです。メニュー・ツールバー・グリッドと波形・右パネル（ホールド検査器、映像、ヘッダー、グリッド設定、音源オフセット、キー音一覧）・ステータスバーから成ります。ウィンドウ全体のショートカット (`Ctrl+N/O/S/Z/Y`, `Space`, `Delete`, 方向キー, `Esc`)、未保存で閉じる際の 3 択、補助ウィンドウを種類ごとに 1 つだけ開く制御、中ボタンスクラブ、再生カーソル追従を処理します。 |
| **[TimelineControlBase.LoopRegion.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | 区間リピート帯と A・B 線をグリッドと波形で同じ方式により描画します。小節位置 → 座標はノーツと同じ規則 (`MeasurePositionToTimeline`) です。帯はグリッド線の下、線はグリッド線の上に描いて小節線に隠れないようにし、`"A"`/`"B"` の文字は 1 レーン目のノーツを覆わないよう波形側にのみ書きます。 |
| **[TimelineControlBase.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs)** | グリッドと波形が共用する基底クラスです。ズーム・BPM・時間軸プロパティ、タイムライン長さ式 (`ComputeTimelineLength` — メインウィンドウも呼び出します)、グリッド線列挙 (`EnumerateGridLines`)、音源オフセットを反映した比率変換 (`AudioRatio`)、再生カーソルと BPM 変更点滅を描画します。→ [grid_specification.md](../specifications/grid_specification.md) |
| **[NoteGridControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs)** | グリッド盤とノーツを描画します。ホールド・連打胴体（黄・ピンク）をノーツより先に描き、ペアずれノーツをオレンジの点線で囲みます。左クリック配置（グリッドスナップ on/off）、右クリック削除、ドラッグ選択（`Ctrl`/`Shift` で追加、矩形の時間区間のみ二分探索）を受け付けます。グリッド・ノーツは **見える区間のみ** 描き（背景矩形はクリックを受けるため切り取らない）、描画・クリックごとに `CaptureAxis()`/`CaptureNoteStyle()` でプロパティを 1 回だけ読みます。ノーツ画像の右上に登場方向三角形を載せ（速度丸は方向を紛らわすため廃止）、`ShowNoteSpeed` がオンなら左上に速度数字バッジを別途描きます（デフォルトオフ、`settings.json` に保存）。 |
| **[OggWaveformControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/OggWaveformControl.cs)** | 音源波形バーと小節番号・秒ラベル (`#003 (5.7600s)`) を描きます。オンセット縦線は判断を惑わせるため削除しました（再追加しないこと）。左クリック・ドラッグで再生位置を移動します。 |
| **[VideoPreviewControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)** | WebView2 ウィンドウをグリッド横に付けて映像を表示し（ビデオ読み込み時に遅延初期化）、仮想ホストでローカルファイルを開き、再生位置を 0.2 秒ごとに合わせます。→ [video_ogg_principles.md](video_ogg_principles.md) |
| **[NumberBox.cs](../../muse%20dash%20bms%20editer/Views/Controls/NumberBox.cs)** | Avalonia 12 `NumericUpDown` の UIA `decimal` 例外を回避するための数値入力コントロールです。 |
| **[ConfirmWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml)** | 確認/キャンセル・通知専用・保存/保存しない/キャンセルの 3 択をすべて担うダイアログです。ウィンドウをそのまま閉じると常に「キャンセル」になります。 |
| **[ControlPanelWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ControlPanelWindow.axaml)** | 🎛️ コントロールパネルウィンドウ（モードレス）です。リスト項目にはコマンドを付けず、押す操作はすべてリスト外のボタンに置いています。 |
| **[NoteSearchWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml)** | 🧰 検索 / 削除 / 置換ウィンドウ（モードレス）です。`Esc` で閉じます。 |
| **[NoteStatsWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteStatsWindow.axaml)** | 📊 統計ウィンドウ（モードレス、閲覧専用）です。 |
| **[WavPaletteWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/WavPaletteWindow.axaml)** | 🎨 キー音パレットウィンドウ（モードレス）です。複数の WAV を一度に追加できます。 |

`MainWindow` コードビハインドは役割別の partial ファイル 6 つに分かれています（動作はそのまま、1,100 行あった 1 ファイルを分割しました）。

| ファイル | 担当内容 |
| :--- | :--- |
| `MainWindow.axaml.cs` | コンストラクタ・ビューモデル接続・ウィンドウ閉じる確認・ビューモデルプロパティ変化に応じたグリッド方向/スクロール/再生カーソル追従 |
| `MainWindow.Files.cs` | 開く・保存・フォルダ/音源/映像読み込み・鍵盤 BMS 読み込み・キー音追加・ファイル関連付け |
| `MainWindow.Keyboard.cs` | ショートカット（トンネル段階 `Space`、`Ctrl` 組み合わせ、グリッド編集キー、単一キーショートカット） |
| `MainWindow.Tools.cs` | モードレス補助ウィンドウ（検索・統計・コントロールパネル・キー音パレット）表示、ノーツ画像読み込み |
| `MainWindow.Scrub.cs` | 波形・グリッド上のマウススクラブ、再生中クリックでの停止 |
| `MainWindow.Desktop.cs` | 実アプリでのみ有効にするサービス（設定・自動保存・ドラッグ＆ドロップ・単一インスタンス受信・外部変更検知） |

---

## 🚀 6. アプリエントリポイント · 配布

| ファイル名 | 役割 |
| :--- | :--- |
| **[Program.cs](../../muse%20dash%20bms%20editer/Program.cs)** | Avalonia アプリを起動します。未処理例外は `%LocalAppData%\muse dash bms editer\logs\` に残します（`Services/CrashLog.cs`、最新 20 件のみ残し古い `crash-*.log` は削除）。**単一インスタンス**: 名前付きミューテックス (`Local\MuseDashBmsEditer_SingleInstance`) で起動済みウィンドウを探し、あればコマンドライン譜面パスをセッション別名前付きパイプ (`MuseDashBmsEditer_IpcPipe_{SessionId}`) で渡して終了します。受け取った側は `App.RaiseExternalOpenRequested` で譜面を開きます。 |
| **[App.axaml / .cs](../../muse%20dash%20bms%20editer/App.axaml)** | Fluent テーマを適用してメインウィンドウを作成します。 |
| **[personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml)** | 1 番個人用 (`muse dash 1 bms editer 1.exe`、アセット内蔵) · 2 番リリース用 (`muse dash 1 bms editer 2.exe`、アセット分離) の単一 exe 配布プロファイルです。 |

---

## 🐍 6-1. CLI 補助ユーティリティ (`tools/`)

| ファイル名 | 役割 |
| :--- | :--- |
| **[downmix_variety_master.py](../../tools/downmix_variety_master.py)** | 鍵盤 BMS（Sixtar Gate 等）を Muse Dash 2 レーン (`hwa2.bms`) へ変換するオーガニックダウンミックス CLI です。フレーズクラスタリング、ロングスパンセクションテーマ、ボス演出、クライマックスシーン切り替え、1920 超の小節分割に対応します。 |
| **[convert_circle_cover.py](../../tools/convert_circle_cover.py)** | 曲フォルダの `cover.png` を `cover_orig.png` にバックアップしたうえで、中央 1:1 クロップおよび 4 倍スーパーサンプリング円形マスクをアトミックに適用する Python CLI です。 |

---

## 🧪 7. テスト (`muse dash bms editer.Tests/`)

xUnit + Avalonia Headless です（**537 件**のテスト、v0.2.3 基準）。ヘッドレスウィンドウはディスパッチャースレッド 1 本を共有するため並列実行を無効にしています (`AssemblyInfo.cs`, `HeadlessAppFixture.cs`, `HoldTestSupport.cs`)。

| グループ | ファイル |
| :--- | :--- |
| ファイル往復 · 保存安全 | `BmsRoundTripTests` · `RoundTripCleanlinessTests` · `SaveIntegrityTests` (条件ブロック含む) · `EncodingDetectionTests` · `AudioOffsetTests` |
| 時間軸 · グリッド · 波形 | `ChartTimelineTests` · `GridLineTests` · `WaveformTimeAxisTests` · `TimelineRenderingTests` (重畳コントロール・ビューポート) |
| BPM · グリッド判定 | `IbmscBpmDetectorTests` · `GridFitAdvisorTests` · `GridFitAdviceUiTests` |
| 自動保存 · 設定 | `AutoSaveAndSettingsTests` |
| 編集 · 元に戻す · 変更フラグ | `NoteEditingTests` · `EnhancedEditingTests` · `UndoRedoTests` · `DirtyTrackingTests` |
| ホールドペア | `HoldPairingTests` · `HoldRenderingTests` (ピクセル) · `HoldPanelSmokeTests` |
| ノーツ画像 · シーン · 速度 · フィルタ | `NoteIconTests` · `NoteIconImporterTests` · `NoteSpeedTests` · `SceneConvertTests` · `WavSearchTests` |
| ダウンミックス | `DownmixTests` · `DownmixRealChartTests` |
| ウィンドウ · 補助ウィンドウ | `WindowSmokeTests` · `UndoUiSmokeTests` · `ControlPanelTests` · `LoadPerformanceTests` |
| オーディオ · 耐性 · その他 | `KeySoundPlayerTests` · `PlaybackSpeedAndKeySoundTests` · `LoopPlaybackTests` (区間リピート: 実再生巻き戻り・`[`/`]`/`L` キー・帯ピクセル) · `FolderMediaTests` · `AuditResilienceTests` · `AuditV017Tests`～`AuditV024Tests` および `AuditV0216Tests` 以降のバージョン別スイート · `RepositoryConsistencyTests` (バージョン・SDK・パッケージング規則・ドキュメントリンク) · `ChartFuzzTests` (ランダム譜面 600 件の開く→保存→開く) |

> `DownmixRealChartTests`、`DownmixTests`、`HoldPairingTests`、`NoteIconImporterTests` の「実譜面/アセット」テストはこの開発 PC のゲームフォルダ (`H:\…`) を読み込みます。
> フォルダがない PC では 1 行だけログを残して **成功** で終了します（スキップには数えません）。
