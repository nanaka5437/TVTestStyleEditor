# TVTest Style Editor

`TVTest.style.ini` を GUI で快適に編集・比較・同期するための Windows スタンドアロンツールです（.NET 11 / WinForms）。

## 主な機能

- **コメント保持型の INI 編集**
  - `TVTest.style.ini` の「先頭の `;` を外してデフォルト値を上書きする」仕様に対応しています。
  - 既存のコメント、未知のキー（プラグイン独自キーなど）、文字コード（UTF-8 BOM 有無 / Shift-JIS）、改行コードを保持したまま保存します。
- **高速な一覧表示・検索**
  - 左ペインのカテゴリツリー（有効化件数バッジ付き）と、右ペインのダブルバッファリング対応 `DataGridView` により、300 項目以上の全件表示・検索・フィルタ（「有効（上書き中）のみ表示」）が高速に動作します。
  - `main-window.corner.style` や `channel-osd.logo.effect` の選択肢ドロップダウン、数値＋単位（`なし (論理px)` / `px` / `pt` / `dp`）、`true`/`false` 選択に対応しています。
- **Visual Studio デザイナー風のライブプレビュー＆直接編集**
  - **全 5 シーン対応**: メインウィンドウ・パネル・OSD・EPG 番組表・ホーム/チャンネル選択画面のプレビューを切り替え可能（左ツリーや右グリッドの選択に合わせて自動切替）。
  - **クリック選択＆Box Model 余白ガイド**: パーツをクリックすると右ペインが該当キーに自動絞り込みされ、margin（オレンジ）／padding（緑）を半透明オーバーレイで可視化します。
  - **黄色ハンドルによるドラッグ直接編集**: 選択中パーツのハンドルをドラッグしてサイズ・余白をリアルタイム調整可能（`Shift` キー併用で 4 刻みスナップ）。
  - **プレビューズーム（100%〜300%）**: `Ctrl + マウスホイール` または上部バーのズーム選択で拡大表示し、細かい余白やドラッグハンドルを操作しやすくできます。
  - **Undo / Redo 対応**: 表編集・ドラッグ調整・一括設定・プリセット適用のすべてで `Ctrl+Z` / `Ctrl+Y` が使えます。
  - **TVTest.ini 配色連動 & DPI 切替**: 同フォルダの `TVTest.ini` から `[ColorScheme]` を読み込み、100%〜200% DPI での見え方をその場で確認できます。
- **複数環境のプロファイル管理・2ファイル比較同期・プリセット**
  - 複数の TVTest フォルダ（例：`TVTest64bit` と `TVTest64bit TvtPlay`）をプロファイル登録して素早く切り替えられます。
  - 2つの `TVTest.style.ini` の差分を一覧表示し、選択した項目を **左 → 右 / 右 → 左** へコピー同期できます。
  - **プリセット適用 / 管理**: 標準プリセット（Win11 角丸・コンパクト・高 DPI 向け）や、現在の有効設定をカスタムプリセットとして保存・他環境へ適用できます。
- **安全・便利な補助機能**
  - **保存して TVTest を起動 / 再起動** (`Ctrl+Shift+R`): 同フォルダの `TVTest.exe` だけを終了して再起動し、変更をすぐ実機確認できます。
  - **4方向余白の一括設定**: 右ペインの `.left/.top/.right/.bottom` 項目を右クリックして 4 方向をまとめて編集できます。
  - 保存前の変更行差分プレビュー、保存時の `.bak` 自動バックアップ＆**ワンクリック復元**
  - ファイル／TVTest フォルダのドラッグ＆ドロップ読み込み
  - OS 設定に追従するダークモード対応（`OS設定に追従` / `ダークモード` / `ライトモード` 切替可）

## 動作環境・ビルド方法

- **開発 / ビルド環境**: .NET 11 SDK (`net11.0-windows`) / Windows 10・11

### ビルド

```powershell
dotnet build -c Release
```

### 自己完結型 単一 EXE のパブリッシュ

```powershell
dotnet publish -c Release -o publish
```

`publish\TVTestStyleEditor.exe` が生成されます。

## 構成

```text
TVTestStyleEditor/
├── Models/
│   ├── AppConfig.cs         # プロファイル・テーマ設定の永続化
│   ├── StyleIniDocument.cs  # コメント・文字コード保持型 INI パーサー
│   └── StyleSchema.cs       # Template.style.ini からのスキーマ自動生成
├── Resources/
│   └── Template.style.ini   # TVTest 標準スタイル設定テンプレート (UTF-8)
├── UI/
│   ├── MainForm.cs          # メイン画面
│   ├── DiffSyncDialog.cs    # 2ファイル比較・同期ダイアログ
│   ├── ProfileManagerDialog.cs # プロファイル管理ダイアログ
│   └── TextDiffDialog.cs    # 未保存変更の差分プレビュー
├── Program.cs
└── TVTestStyleEditor.csproj
```

## ライセンス

[MIT License](LICENSE)
