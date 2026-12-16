# CRC3D3.ModItemExplorer.Plugin

COM3D2 の Mod（`.menu`・`.model`・`.mate`・`.tex`・`.asset_bg`・`.nei`）と CRC 3D 3 公式の小道具 prefab を CRC 3D 3（URP）のシーンに置く BepInEx プラグイン。`COM3D2.ModItemExplorer.Plugin` のコードを写し、メイドの着せ替えを外し、Mod の読み込みとモデルの配置だけを CRC 用に書き換える。GitHub で公開する前提。
親ディレクトリの `D:\CRC 3D 3\work\CLAUDE.md` も適用される。

## どこに何があるか

| ファイル | 役割 |
|---|---|
| `docs/port-plan.md` | 移植の計画と結果。ファイルごとの扱い、COM3D2 の API の置き換え、決めたこと、残っているリスク。判断に迷ったらこれを最優先にする |
| `docs/experiments/2026-12-09-experiments.md` | 技術選択の根拠にした実機とコーパスの実験 |
| `docs/experiments/runtime-report.md` | 実機での組み立て、描画、寿命の確認の記録 |
| `docs/experiments/official-objects-survey.md` | 公式のゲーム内オブジェクトの調査。`official-objects/*.tsv` は実機で集めた全キーで、`OfficialBgObjectNamesTests` の入力 |
| `docs/experiments/proto/corpus_scan.py` | コーパスを独立に読む参照用スキャナー。`CorpusTests` の失敗の集合と突き合わせる |
| `docs/experiments/proto/send-input.ps1` | 実機の確認で、ゲームのウィンドウへ OS のキーとマウスの入力を送る |
| `src/Formats/` | `.tex`・`.mate`・`.model`・`.menu`・`.pmat` の解析。`UnityEngine.Object` を作らない |
| `src/Files/` | Mod フォルダーのファイル名の索引 |
| `src/Rendering/` | `.menu`・`.model` からモデルの GameObject・Mesh・Material・Texture2D を作る。`Rules/` は実機なしでテストできる規則表 |
| `src/Placement/` | `SpawnPoint` は追加の既定位置。`PreviewView` は仮配置を Overlay カメラで描き、画面中心の深度から置く点を求める |
| `src/BgObject/` | 公式の小道具。`OfficialBgObjectNames` は実機なしでテストできる名前とカテゴリの規則、`OfficialBgObjectLoader` は Bg カタログと景品データの読み込み |
| `src/Camera/` | フリーカメラ。`FreeCameraMotion` は実機なしでテストできる動きの計算、`FreeCameraManager` はゲームのカメラの切り替えと入力 |
| `src/Input/` | 開閉キーと入力欄のキーをゲームに届かせるかの判断 (`HotkeyInputRule`) と、フィールドのカーソルの規則 (`FieldCursorRule`) |
| `src/MTEUtilsCrc/` | MTEUtils のうち CRC でコンパイルできないファイルの代わり。出どころは中の `README.md` |
| `src/Diagnostics/RuntimeChecks.cs` | 実機の確認で `eval_csharp` から呼ぶ入口 (`Status`・`Census`・`Place`・`StartLifecycle`) |
| `src/` のそれ以外 (`Manager/`・`ModelPlacement/`・`ModItemWindow.cs` など) | 移植元のコミット `481f99a` から写したコード。ファイルごとの扱いは `docs/port-plan.md` の 1 節 |
| `tools/port/copy-source.ps1` | 手順 a で移植元を写したスクリプト。写したファイルが移植元のコミットとバイト列で同じかを確かめる |
| `tools/release/` | `bump-version.bat`・`release.bat`・`deploy.bat` の本体 |
| `tests/CRC3D3.ModItemExplorer.Plugin.Tests/` | `Formats`・`Files`・`Rendering/Rules`・`FreeCameraMotion`・`OfficialBgObjectNames` の単体テスト、コーパステスト |
| `MTEUtils/` | 上流サブモジュール。必要なファイルだけ csproj でリンクする |

## コマンド

- ビルド: `dotnet build -p:GameDir="D:\CRC 3D 3"`
- テスト: `dotnet test tests/CRC3D3.ModItemExplorer.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`
- コーパステスト: 環境変数 `MIE_CORPUS` に `;` 区切りで Mod フォルダーを入れて上のテストを実行する（例: `MIE_CORPUS=W:\COM3D2_5\Mod`）。報告の出力先は `MIE_CORPUS_REPORT` で変えられる
- 配備: `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true`（ゲーム停止中のみ。配備先は `BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\`）

## 決まり

- 作業場所は `D:\CRC 3D 3\work\CRC3D3.ModItemExplorer.Plugin`。git worktree は使わない。この作業ディレクトリで `main` から作業ブランチを切ってコミットし、`main` には直接コミットしない
- `main` へは、作業ブランチに `/pstack:no-comments` をかけて直してからマージする
- 移植元 `W:\COM3D2_5\work\COM3D2.ModItemExplorer.Plugin` と `CRC3D3.MToonMaid.Plugin` は読むだけ
- 名前空間は `CRC3D3.ModItemExplorer.Plugin`。MTEUtils 由来は `COM3D2.MotionTimelineEditor` のままにする
- `Formats`・`Files`・`Rendering/Rules`・`Camera/FreeCameraMotion.cs`・`BgObject/BgObjectInfo.cs`・`BgObject/OfficialBgObjectNames.cs` は UnityEngine の構造体だけを使い、テストプロジェクトから実機なしで動かせるように保つ
- バイナリ形式の読み方は COM3D2.5 の `ImportCM`・`TMorph`・`SkinThickness`・`Menu` と同じ順と分岐にする
- 画面と動き (ウィンドウ、レイアウト、タイル表示、モード) は移植元と同じにする。画面を作り直した試作はブランチ `prototype` に残っていて、部品の出どころとして読むだけにする
- コードのコメントとログは日本語
- 実機確認ではセーブをロードするだけで、ゲーム内ではセーブしない

## してはいけないこと

- ユーザーの指示のないリモート作成・`git push`・GitHub Releases への公開
- 移植元や参照用の他リポジトリの変更
- 逆コンパイルしたゲームのソースの取り込み
- ゲームのアセット・セーブデータの恒久的な書き換え
- `.arc`・MyRoom の対応や、衣装スロットへの装着（計画で対象外にした）
- CRC 本体の Prefab のうち公式の小道具（Bg カタログのキーに `odogu` を含むもの）以外の対応。ステージ・建物・NPC・衣装パーツは対象外
