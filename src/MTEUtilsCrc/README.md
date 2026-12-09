# MTEUtilsCrc

UI 基盤の MTEUtils は、リポジトリ直下のサブモジュール `MTEUtils`（`kidonaru/COM3D2.MTEUtils`）から、csproj に列挙したファイルだけをリンクして使う。
ここにあるのは、サブモジュールの中で CRC 3D 3 ではコンパイルできないファイルの代わり。名前空間は上流と同じ `COM3D2.MotionTimelineEditor`。

| ファイル | 代わりにしている上流のファイル | 上流との違い |
|---|---|---|
| `MTEUtils.cs` | `MTEUtils.cs` | COM3D2 のゲーム API に触るメンバーを除いた。ログの出力先 `logOutput` の既定は「何もしない」で、プラグインの `Awake` が BepInEx のロガーへ差し替える。`PluginName` が取り除く接頭辞は `CRC3D3.`。`ExecuteNextFrame` は `coroutineHost` (プラグインが入れる) でコルーチンを回す。`ShowConfirmDialog` は `SystemDialog.OnClick` ではなく `Action` を受ける。`GetReadyMaidList` は `GameMain.CharacterManager.allCharaList` のうち表示中でボーンのあるキャラを返す |
| `HostClients.cs` | `*Client.cs` | CRC には連携先のプラグイン（SceneEditor・MotionTimelineEditor・InputRemapper）が無い。同じ公開シグネチャで、他プラグインを探さず、「相手が居ない」ときに上流が返す値だけを返す。リンクしたファイルとプラグインが呼ぶ型だけを置く |
| `Extensions.cs` | `Extensions.cs` | `GetOrCreate` と `GetOrDefault` だけの写し。上流のほかの拡張は COM3D2 にしかない型 (`TBody`、`Maid`、`IKDragPoint`、`MaidParts` など) を使うか、誰も呼ばない |
| `ModMenuLoader.cs` | `ModMenuLoader.cs`、`BinaryLoader.cs` | `MenuInfo` と、`.menu` をフルパスから `File.ReadAllBytes` で読む `ModMenuLoader.LoadDirect`。`MenuInfo` は `partsColorId` (CRC では無限色の中にある) と `isOfficial` を除き、読んだファイルの `filePath` を足し、`CacheVersion` を 7 にした。コマンドの分割は `Formats/MenuParser` の `GetStringCom` と `GetStringList` を使う。`GameUty` で名前から引く `Load` と、`mod_*.mod` を読む `LoadModDirect` は無い (CRC 版は `mod_*.mod` を一覧に出さない) |

## 複製元

`MTEUtils.cs` と `HostClients.cs` は `CRC3D3.MToonMaid.Plugin` の `src/MTEUtilsCrc/` から複製した（その複製元は `CRC3D3.FieldTweaks` の同名のファイル）。`Extensions.cs` と `ModMenuLoader.cs` はサブモジュールの同名のファイルから写した。

サブモジュールを進めたときは、リンクしているファイルがここに無いメンバーを呼んでいないかをビルドで確かめ、足りないものをここへ足す。
