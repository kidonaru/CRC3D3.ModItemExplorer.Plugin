# CRC3D3.ModItemExplorer.Plugin

COM3D2 の Mod（`.menu`・`.model`・`.mate`・`.tex`・`.asset_bg`・`.nei`）、COM3D2.5 本体の背景・小道具・マイルームアイテム、CRC 3D 3 の小道具を探して、CRC 3D 3 のシーンに置く BepInEx プラグインです。
COM3D2 / COM3D2.5 向けの [COM3D2.ModItemExplorer.Plugin](https://github.com/kidonaru/COM3D2.ModItemExplorer.Plugin) v2.6.0.0 を CRC 3D 3（Unity 2022 / URP）へ移植しました。
画面と操作は移植元のモデル配置モードと同じです。メイドの着せ替えはできません。

## 導入と使い方

導入方法・使い方・設定は、ドキュメントサイトにまとめています。

- [ModItemExplorer のページ](https://kidonaru.github.io/CRC3D3.Docs/plugins/mod-item-explorer)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

質問、要望などは@kidonaruまで (可能な範囲で対応します)
https://twitter.com/kidonaru

## ライセンス

複製したライブラリの出典とライセンスは [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) にあります。

## 開発者向け

- ビルド: `dotnet build -p:GameDir="<ゲームフォルダー>"`
- テスト: `dotnet test tests/CRC3D3.ModItemExplorer.Plugin.Tests -p:GameDir="<ゲームフォルダー>"`
- 配備（ゲーム停止中のみ）: `dotnet build -p:GameDir="<ゲームフォルダー>" -p:Deploy=true`
- `MTEUtils/` はサブモジュールです。クローンは `git clone --recursive` で行ってください。
- 配備と配布用 zip の作成では、隣のフォルダーの `CRC3D3.ShaderServant` リポジトリもビルドし、`BepInEx\plugins\CRC3D3.ShaderServant\` に置きます。リリースする前に、このリポジトリを `CRC3D3.ModItemExplorer.Plugin` と同じフォルダーへクローンしてください。
- 移植の計画と実機の確認の記録は `docs/` にあります。
- フリーカメラの動き（`src/Camera/FreeCameraMotion.cs`）は、COM3D2.SceneEditor.Plugin の `SceneViewCameraController` の計算を写したものです。

### リリース

ゲームフォルダーは環境変数 `GAME_DIR` か、リポジトリ直下の `.env` に `GAME_DIR=D:\CRC 3D 3` と書いて渡します。

1. `bump-version.bat <major|minor|patch>` でバージョンを上げます（バージョンは 3 桁なので `build` は使えません）。下の変更履歴に新しいバージョンの見出し（日付付き）と `- TODO: 変更内容を記載` が入ります。
2. TODO を変更内容に書き換えてコミットし、push します。
3. `release.bat` でテストと Release ビルドを行い、`output\` に配布用 zip を作ります（中身の確認用。公開時は deploy.bat が作り直します）。
4. `deploy.bat -DryRun` で公開前チェックと Release Note を確認し、`deploy.bat` で GitHub Releases に公開します。

## 変更履歴

### 2026/12/19 v0.1.1

- NPRシェーダーのモデルが、後処理を使うと透けて見える問題を修正
- テクスチャの繰り返しを使うMod(例: CB750Fのロゴやストライプ)で、模様が表示されない問題を修正

### 2026/12/18 v0.1.0

- 初版。COM3D2 の Mod、COM3D2.5 の背景・小道具・マイルームアイテム、CRC 3D 3 の小道具をフィールドに置けます。
- 画面中央に仮配置し、`Enter` かダブルクリックで確定します。置いたモデルには形に沿った当たり判定が付きます。
- 配置をディレクトリや親子のツリーで整理し、テンプレートやプリセットとして保存・復元できます。Undo と Redo に対応しています。
- ウィンドウを開いている間はフリーカメラで視点を動かせます。
- CRC3D3.ShaderServant を同梱しています。外部シェーダーのパックを `ShaderServantPacks` に置くと、Mod の生成時にそのシェーダーを使います。
