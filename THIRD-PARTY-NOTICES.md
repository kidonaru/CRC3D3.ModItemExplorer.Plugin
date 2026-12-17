# Third-Party Notices

CRC3D3.ModItemExplorer.Plugin は、以下の第三者のソフトウェアを含むか、それをもとにしています。

## プラグインのソースコード

### COM3D2.MTEUtils

- 出典: https://github.com/kidonaru/COM3D2.MTEUtils
- 対象（どちらも DLL に含まれます）:
  - サブモジュール `MTEUtils/` から csproj でリンクしたファイル
  - `src/MTEUtilsCrc/`: MTEUtils のうち CRC 3D 3 で動かないファイルの代わり。`MTEUtils.cs` と `HostClients.cs` は下の CRC3D3.FieldTweaks から、`Extensions.cs` と `ModMenuLoader.cs` はサブモジュールから写して書き直したもの
- ライセンス: MIT License（全文はこのファイルの末尾。`MTEUtils/LICENSE` と同じ）
- Copyright (c) 2026 kidonaru

### COM3D2.ModItemExplorer.Plugin

- 出典: https://github.com/kidonaru/COM3D2.ModItemExplorer.Plugin （コミット `481f99a`、v2.6.0.0）
- 対象: `src/` のうち `Formats/`・`Files/`・`Rendering/`・`Placement/`・`Input/`・`Diagnostics/`・`MTEUtilsCrc/` を除くファイル（`Manager/`・`ModelPlacement/`・`ModItemWindow.cs` など）。写したうえで、メイドの着せ替えを外し、Mod の読み込みとモデルの配置を CRC 3D 3 用に書き換えた
- ライセンス: MIT License（許諾文は末尾の COM3D2.MTEUtils のものと同じ）
- Copyright (c) 2024 kidonaru

### COM3D2.SceneEditor.Plugin

- `assets/icons/Focus.png` を `src/PluginInfo.cs` に埋め込んで使用
- MIT License（許諾文は末尾の COM3D2.MTEUtils と共通）
- Copyright (c) 2026 kidonaru

### CRC3D3.FieldTweaks

- 出典: https://github.com/kidonaru/CRC3D3.FieldTweaks
- 対象: `src/MTEUtilsCrc/` の `MTEUtils.cs` と `HostClients.cs`（上の COM3D2.MTEUtils のうち CRC 3D 3 で動かないファイルを書き直したもの）
- 作者が同じ

## 同梱するプラグイン

### CRC3D3.ShaderServant

- 出典: https://github.com/kidonaru/CRC3D3.ShaderServant （zip を作った時点の master からビルド）
- 対象: zip の `BepInEx/plugins/CRC3D3.ShaderServant/CRC3D3.ShaderServant.dll`。ModItemExplorer とは別のプラグインで、ModItemExplorer はこれを参照せずにリフレクションで呼ぶ
- ライセンス: GNU General Public License v3.0（全文は同じフォルダーの `LICENSE.txt`）
- krypto5863 氏の [COM3D2.ShaderServant](https://github.com/krypto5863/COM3D2.ShaderServant) を kidonaru が CRC 3D 3 向けに改変したもの

## COM3D2.MTEUtils のライセンス全文

```
MIT License

Copyright (c) 2026 kidonaru

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
