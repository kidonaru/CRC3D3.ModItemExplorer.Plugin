# CRC3D3.ModItemExplorer.Plugin

COM3D2 の Mod（`.menu`・`.model`・`.mate`・`.tex`）を CRC 3D 3 のシーンに置く BepInEx プラグインです。
COM3D2 / COM3D2.5 向けの COM3D2.ModItemExplorer.Plugin から、モデルの読み込みと配置の機能を CRC 3D 3（Unity 2022 / URP）へ移植したものです。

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

- ビルド: `dotnet build -p:GameDir="<ゲームフォルダ>"`
- テスト: `dotnet test tests/CRC3D3.ModItemExplorer.Plugin.Tests -p:GameDir="<ゲームフォルダ>"`
- 配備（ゲーム停止中のみ）: `dotnet build -p:GameDir="<ゲームフォルダ>" -p:Deploy=true`
- `MTEUtils/` はサブモジュールです。クローンは `git clone --recursive` で行ってください
- 設計と実験の記録は `docs/` にあります

### リリース

ゲームフォルダは環境変数 `GAME_DIR` か、リポジトリ直下の `.env` に `GAME_DIR=D:\CRC 3D 3` と書いて渡します。

1. `bump-version.bat <major|minor|patch>` でバージョンを上げます（バージョンは 3 桁なので `build` は使えません）。下の変更履歴に新しいバージョンの見出し（日付付き）と `- TODO: 変更内容を記載` が入ります
2. TODO を変更内容に書き換えてコミットし、push します
3. `release.bat` でテスト・Release ビルドを行い、`output\` に配布用 zip を作ります（中身の確認用。公開時は deploy.bat が作り直します）
4. `deploy.bat -DryRun` で公開前チェックと Release Note を確認し、`deploy.bat` で GitHub Releases に公開します

## 変更履歴

### v0.1.0

- 開発中
