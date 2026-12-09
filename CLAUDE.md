# CRC3D3.ModItemExplorer.Plugin

COM3D2 の Mod（`.menu`・`.model`・`.mate`・`.tex`）を CRC 3D 3（URP）のシーンに置く BepInEx プラグイン。`COM3D2.ModItemExplorer.Plugin` のうち、モデルの読み込みと配置だけを移す。GitHub で公開する前提。
親ディレクトリの `D:\CRC 3D 3\work\CLAUDE.md` も適用される。

## どこに何があるか

| ファイル | 役割 |
|---|---|
| `docs/design.md` | 設計書。判断に迷ったらこれを最優先にする |
| `docs/experiments/2026-12-09-experiments.md` | 技術選択の根拠にした実機とコーパスの実験 |
| `docs/experiments/runtime-report.md` | 実機での組み立て、描画、寿命の確認の記録 |
| `docs/experiments/proto/corpus_scan.py` | コーパスを独立に読む参照用スキャナー。`CorpusTests` の失敗の集合と突き合わせる |
| `src/Plugin.cs` | BepInEx の起動処理、ウィンドウの開閉 |
| `src/Formats/` | `.tex`・`.mate`・`.model`・`.menu`・`.pmat` の解析。`UnityEngine.Object` を作らない |
| `src/Files/` | Mod フォルダーのファイル名の索引 |
| `src/Catalog/` | `.menu` の一覧とキャッシュ |
| `src/Rendering/` | `.menu`・`.model` からモデルの GameObject・Mesh・Material・Texture2D を作る。`Rules/` は実機なしでテストできる規則表 |
| `src/Library/` | 今の索引・一覧・テクスチャを持ち、ワーカースレッドで読み直す |
| `src/Placement/` | 配置の一覧 (`PlacementManager`)、ボーンへのアタッチ、追加の既定位置。`State/` は実機なしでテストできる状態・履歴・プリセット |
| `src/Gizmo/` | 配置のギズモの描画と掴む操作 (`GizmoDriver`) |
| `src/UI/` | ウィンドウ (`ExplorerWindow` とタブごとの partial)、入力の遮断 (`WindowManager`)、選択の点滅、一覧のアイコン。`Rules/` は実機なしでテストできる数値の入力の規則 |
| `src/Input/` | 開閉キーと入力欄のキーをゲームに届かせないパッチ (`GameHotkeyGuard`) とその判断 |
| `src/Settings/` | `BepInEx\config\CRC3D3.ModItemExplorer.Plugin.xml` の読み書き |
| `src/Diagnostics/RuntimeChecks*.cs` | 実機の検証で `eval_csharp` から呼ぶ静的メソッド。`StartLifecycle` は配置の寿命、`StartUiCycle` はウィンドウを通した操作と後片付けの確認 |
| `src/MTEUtilsCrc/` | MTEUtils のうち CRC でコンパイルできないファイルの代わり |
| `MTEUtils/` | 上流サブモジュール。必要なファイルだけ csproj でリンクする |

## コマンド

- ビルド: `dotnet build -p:GameDir="D:\CRC 3D 3"`
- テスト: `dotnet test tests/CRC3D3.ModItemExplorer.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`
- コーパステスト: 環境変数 `MIE_CORPUS` に `;` 区切りで Mod フォルダーを入れて上のテストを実行する（例: `MIE_CORPUS=W:\COM3D2_5\Mod`）。報告の出力先は `MIE_CORPUS_REPORT` で変えられる
- 配備: `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true`（ゲーム停止中のみ。配備先は `BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\`）

## 決まり

- 作業場所は `D:\CRC 3D 3\work\CRC3D3.ModItemExplorer.Plugin`。git worktree を使わず、ブランチ `main` で直接作業する
- 移植元 `W:\COM3D2_5\work\COM3D2.ModItemExplorer.Plugin` と `CRC3D3.MToonMaid.Plugin` は読むだけ
- 名前空間は `CRC3D3.ModItemExplorer.Plugin`。MTEUtils 由来は `COM3D2.MotionTimelineEditor` のままにする
- `Formats`・`Files`・`Catalog`・`Rendering/Rules`・`Placement/State`・`UI/Rules` は UnityEngine の構造体だけを使い、テストプロジェクトから実機なしで動かせるように保つ
- バイナリ形式の読み方は COM3D2.5 の `ImportCM`・`TMorph`・`SkinThickness`・`Menu` と同じ順と分岐にする
- コードのコメントとログは日本語。移植元のコメントもコピー時に規約に合わせて直すか消す
- 実機確認ではセーブをロードするだけで、ゲーム内ではセーブしない

## してはいけないこと

- ユーザーの指示のないリモート作成・`git push`・GitHub Releases への公開
- 移植元や参照用の他リポジトリの変更
- 逆コンパイルしたゲームのソースの取り込み
- ゲームのアセット・セーブデータの恒久的な書き換え
- `.arc`・`.asset_bg`・MyRoom・Prefab の対応や、衣装スロットへの装着（設計で対象外にした）
