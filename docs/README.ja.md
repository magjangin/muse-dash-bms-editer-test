[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> このドキュメントは韓国語版の翻訳です。

# 📚 BMS Editer ドキュメントアーカイブ (Documentation Index)

BMS Editer プロジェクトの設計アーキテクチャ、技術的実装原理、ゲーム別 MOD 連携ガイド、機能仕様書、課題トラッカーをまとめた公式ドキュメントハブです。

> [!TIP]
> **エディタを使いにお越しの方は、まずこの 3 つからお読みください。**
> * 📖 [ユーザーマニュアル](guides/editor_manual.ja.md) — どこを押すと何が起きるか、マウス・キーボード・補助ウィンドウのすべて
> * 🧯 [トラブルシューティング](guides/troubleshooting.ja.md) — 開けない · 音が出ない · キーが変な所へ行く · ゲームで違って見える
> * ✅ [ゲーム投入前チェックリスト](guides/release_checklist.ja.md) — 保存直前に目を通す 10 行

---

## 📁 フォルダ別ドキュメント構成 (Structure)

```
docs/
├── README.md                          # [現在のファイル] ドキュメント全体インデックスおよびナビゲーションガイド
├── architecture/                      # アーキテクチャおよびコアエンジン実装原理
│   ├── code_explanation.md            # ソースコード全体構成およびクラス/モジュール別詳細説明書
│   ├── bpm_sync_principles.md         # BPM 変化(#xxx03/#xxx08)および変拍子(#xxx02)の同期原理
│   └── video_ogg_principles.md        # ローレベルオーディオ/ビデオ連携およびオンセット(Onset)検出原理
├── guides/                            # 🎮 作業ガイドおよびゲーム別 MOD・譜面注入連携ガイド
│   ├── editor_manual.md               # 📖 ユーザーマニュアル — 画面構成、マウス・キーボード操作、補助ウィンドウ、保存・元に戻す
│   ├── troubleshooting.md             # 🧯 トラブルシューティング — 症状別の原因と今すぐやること (回避策含む)
│   ├── release_checklist.md           # ✅ ゲーム投入前チェックリスト — エディタでは正常なのにゲームでずれる点
│   ├── beat_sync_workflow.md          # 波形・BPM・再生速度でタイミングを合わせる作業手順ガイド
│   ├── keyboard_bms_downmix.md        # 🎹 鍵盤 BMS (4K/5K/7K) → Muse Dash 2 レーン読み込みルール・実測
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) カスタム譜面/キー音注入ガイド
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) メタデータ/譜面注入ガイド
│   ├── muse_dash.md                   # Muse Dash (Il2Cpp) カスタム譜面マッピングおよび永久保存ガイド
│   └── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6 レーン譜面およびフリック/フェアリーガイド
├── specifications/                    # 仕様および規格定義書
│   └── grid_specification.md          # 小節内部グリッド分割ルールおよび基本動作仕様書
├── plans/                             # 🗺️ 着手前に書いておく計画書 (確認済みの事実 / まだ推測の区別)
│   ├── muse_dash_specialization.md    # Muse Dash 専用化計画 — ペアルール実測、段階(P0～P4)、リスク
│   └── note_circle_icon.md            # 丸ノーツ内の画像 — 可否・サイズ(1:1, 64×64)・速度計測
└── issues/                            # 品質管理および課題追跡
    ├── known_issues.md                # バグ修正記録、未解決課題、実機検証チェックリスト
    ├── authoring_time.md              # ⏱️ 譜面作成時間の警告 · 実測記録 · 改善候補
    └── usability_review.md            # 🧭 実使用チェック — 🛡️ 安全装置(S) · 使う人が詰まる点(U-1～U-18)

tools/                                 # (リポジトリルート) Python 補助 CLI ユーティリティ
├── downmix_variety_master.py          # 🎹 鍵盤 BMS -> Muse Dash オーガニックダウンミックス CLI (フレーズ・ボス・クライマックス演出)
└── convert_circle_cover.py            # 🖼️ インゲームディスク UI 用 1:1 円形カバー(cover.png)生成ツール
```

---

## 📑 詳細ドキュメント要約

### 1. システム構成および原理 (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.ja.md)**: Models、Services、ViewModels、Views/Controls 内の全ソースファイルの責務とアーキテクチャ上のデータフローを詳しく説明するコード説明書です。
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.ja.md)**: `ChartTimeline` により小節位置 ↔ 絶対時刻の変換を統一し、変拍子や可変 BPM 環境でグリッド・波形・再生ヘッドを精密に同期させる数学的原理を扱います。
* **[video_ogg_principles.md](architecture/video_ogg_principles.ja.md)**: Win32 `waveOut` 低遅延オーディオストリーミング、`NVorbis` ベースのバックグラウンドデコード、エネルギー変化率に基づくオーディオオンセット (Onset) 検出、`WebView2` 映像タイムラインのリアルタイムロックアルゴリズムを説明します。

### 2. 作業ガイドおよびゲーム別 MOD 連携 (`guides/`)
* **[editor_manual.md](guides/editor_manual.ja.md)**: 📖 **ユーザーマニュアル。** 画面構成とグリッド色の意味、✏️ 選択/編集モード、マウス・キーボード操作全般（方向キー移動ルール含む）、再生、4 つの補助ウィンドウ（🧰 検索 · 🎨 パレット · 📊 統計 · 🎛️ コントロールパネル）の使い方、キー音・HEADER・グリッド設定、元に戻す範囲、開く・保存動作を 1 か所にまとめました。**キーが意図しない場所へ行くケース**とその回避策も記載しています。
* **[troubleshooting.md](guides/troubleshooting.ja.md)**: 🧯 **トラブルシューティング。** 「ファイルを開けませんでした (Access denied)」、キー音が聞こえない、`Space` が別のボタンを押す、ホールド検査器の 🔴 メッセージの読み方、保存時の警告と `.bak`、ゲームでだけ異なって見えるケースを **症状 → 原因 → 対処** の順に整理しました。エディタの不具合である項目は修正までの回避策を記載しています。
* **[release_checklist.md](guides/release_checklist.ja.md)**: ✅ **ゲーム投入前チェックリスト。** 音源オフセット 0 · ホールドペア問題 0 · ゲームが読まないレーン (`16` `11` `12`) · 未登録の番号 · 地上/空中 UID · `#xxx03` BPM 変化 · キー音ファイルの配置 · 保存後に再度開いて数値比較まで、**エディタ内のどこを見ればよいか**とあわせて 10 行にまとめました。
* **[keyboard_bms_downmix.md](guides/keyboard_bms_downmix.ja.md)**: 🎹 **鍵盤型 BMS (4K/5K/7K) を Muse Dash の 2 レーン (地上 `13` · 空中 `14`) に折りたたむ読み込み機能**の使い方とルールです。読み込むチャンネル、ロングノーツを始点・終点ノーツ（ゲームプロファイルのキー音値・ファイル名）としてのみ読むルール、レーン配分、何を移し何を捨てるか、自動生成されるキー音定義、実譜面 20 曲の実測（生存率 96.4% · ペア問題 0 件）を扱います。**出力されるのはリズムの骨組みであり、完成した譜面ではありません。**
* **[beat_sync_workflow.md](guides/beat_sync_workflow.ja.md)**: 固定された波形の上にグリッドを合わせる作業ガイドです。**波形を見るだけではずれを見分けられないときに再生速度 (0.1x～1.0x) を下げて耳で確認する方法**と、症状別の原因切り分け（音源オフセット / BPM 小数点 / BPM 変化・変拍子・`#STOP` / オンセット信頼度）を扱います。
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.ja.md)**: Unity Mono ベースの *Sixtar Gate: STARTRAIL* (`sxtg2`) において、BMS Editer のレーンを Solar (4K) / Lunar (5K+Gate) モードへマッピングし、ロングノーツ (`02`/`03`) とゲート開閉 (`04`/`05`) を注入するガイドです。
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.ja.md)**: Il2Cpp ベースの *Sixtar Gate: STARGAZER* における 4 方向回転型レーン (`16, 12, 13, 11`)、`#WAV` ファイル名ベースのロングノーツ判別、分数ロスレス `Area/BeatInfo` 注入ガイドです。
* **[muse_dash.md](guides/muse_dash.ja.md)**: Il2Cpp ベースの *Muse Dash* 2 レーン（地上/空中）構造に合わせた譜面マッピング (`13, 14, 15, 18`)、6 桁 UID オブジェクト指定、ホールド/連打の自動マッチングおよび永久保存 (Archive) ガイドです。
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.ja.md)**: Unity Mono ベースの *GUNVOLT RECORDS Cychronicle* (`GRC2`) における左右 6 レーンマッピング (`16, 11, 12` vs `14, 15, 18`)、8 方向フリック (`03～0A`) およびフェアリーアーク (`11～18`, `1A/1B`) 注入ガイドです。

### 3. 規格および動作仕様 (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.ja.md)**: 1 小節あたりデフォルト 16 分割（16 ビットスナップ）のグリッド描画ルール、拡大・縮小比率、主要拍線 (Beat Line) の判定ロジック仕様を定義します。

### 4. 着手前計画 (`plans/`)
* **[muse_dash_specialization.md](plans/muse_dash_specialization.ja.md)**: 🗺️ Muse Dash 専用化計画書です。MOD ソースで確認したペアルール 12 件 (F-1～F-12)、段階別着手順序 (P0～P4)、リスクと **この計画が誤り得る箇所**、未決定事項 (Q-1～Q-4) を書き留めています。**「何が確認済みで何がまだ推測か」を先に記すドキュメントです。**
* **[note_circle_icon.md](plans/note_circle_icon.ja.md)**: 🟢 グリッドの丸ノーツ内に種類別画像を入れる方法です。ヘッドレスレンダラで実ピクセルまで確認し（可否 · 1:1 64×64 推奨 · 事前ベイク方式が最速）、**UID ベースのノーツ画像 (`NoteIcons.cs`, `NoteIconImporter.cs`) として実装されました。**

### 5. 課題および品質管理 (`issues/`)
* **[known_issues.md](issues/known_issues.ja.md)**: 潜在課題の解決経緯（条件ブロック保持、キー音ネイティブミキシング、描画整合性、🎛️ コントロールパネル、元に戻す · ホールドペア検査器 · 🎹 鍵盤 BMS ダウンミックス、v0.1.6～v0.2.4 監査・最適化履歴）、現在の残課題、実環境テスト確認記録を網羅しています。
* **[usability_review.md](issues/usability_review.ja.md)**: 🧭 **実使用チェック（2026-09-24 着手、v0.1.5～v0.2.4 完了分を反映）。** **🛡️ 安全装置 (S-1～S-8)** と **🧭 ユーザビリティ (U-1～U-18)** を 🥇 → 🥉 の順で整理し、実装状況とコード位置を併記しています。
* **[authoring_time.md](issues/authoring_time.ja.md)**: ⚠️ **譜面作成時間の実測と改善記録。** Muse Dash 340 ノーツ = 約 4 時間の第 1 回実測と、ペア検査・元に戻す・ノーツ画像適用後の 479 ノーツ = 約 2 時間の第 2 回実測 (2026-10-19) および残る改善候補を整理しました。

### 6. CLI 補助ユーティリティ (`tools/`)
* **[downmix_variety_master.py](../tools/downmix_variety_master.py)**: 鍵盤 BMS から 2～3 連打フレーズクラスタリング、ロングスパンセクションテーマ、ボス演出、クライマックスシーン切り替えを適用した Muse Dash 譜面 (`hwa2.bms`) を生成する独立 Python CLI です。
* **[convert_circle_cover.py](../tools/convert_circle_cover.py)**: 曲フォルダの `cover.png` を `cover_orig.png` にバックアップしたうえで、中央正方形クロップ + 4 倍スーパーサンプリングアンチエイリアス円形マスクを適用する Python CLI です。
