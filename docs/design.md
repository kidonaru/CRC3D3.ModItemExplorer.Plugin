# CRC3D3.ModItemExplorer.Plugin の設計

COM3D2 の Mod (`.menu`、`.model`、`.mate`、`.tex`) を CRC 3D 3 のシーンに置く BepInEx プラグイン。`COM3D2.ModItemExplorer.Plugin` のうち、モデルの読み込みと配置だけを移す。衣装変更、メイドプリセット、モーション、ほかのプラグインとの連携は持たない。

技術選択の根拠は [experiments/2026-12-09-experiments.md](experiments/2026-12-09-experiments.md) にある。

## 仕様

| 項目 | 決定 |
|---|---|
| 名前 | `CRC3D3.ModItemExplorer.Plugin` (GUID も同じ) |
| ウィンドウの開閉キー | 既定 `Alt+I` |
| Mod の読み込み先 | `<GameDir>\Mod` (無ければ作る) と、設定で足した追加パス (複数)。ディレクトリのシンボリックリンクとジャンクションはたどる |
| 周辺機能 | キャラのボーンへのアタッチ、配置プリセットの保存と読込、Undo/Redo、手動の再読込 |
| 対象外 | `.arc`、`.asset_bg`、MyRoom、Prefab、ホットリロード (自動監視)、衣装スロットへの装着 |
| シーンの切り替え | `SceneManager.sceneLoaded` が `LoadSceneMode.Single` で来たら、配置を全部消して資源を解放する |

## 層と依存の向き

依存は上から下へだけ向く。`Formats` と `Catalog` の純粋な部分は UnityEngine の構造体 (`Vector3`、`Color`、`Matrix4x4`、`BoneWeight`、`Rect`、`TextureFormat`) だけを使い、`UnityEngine.Object` を作らない。この部分はテストプロジェクトから実機なしで動かせる。

```
UI ── Placement ── Rendering ── Formats
 │        │            │
 │        └── Gizmo    └── Files
 └── Catalog ── Files, Formats
```

## Formats: バイナリ形式の解析

COM3D2.5 の `ImportCM` / `TEX` / `Menu` と同じ順で読む。どの関数もファイルの内容 (`byte[]`) を受け取り、例外を外へ出さずに `ParseResult<T>` を返す。

```csharp
public enum TailKind { None, StaleOverwrite, Unknown }

public readonly struct ParseResult<T>
{
    public T Value { get; }          // 失敗時は default
    public string Error { get; }     // 成功時は null
    public bool Ok => Error == null;
    public TailKind Tail { get; }
    public int TailBytes { get; }
}
```

- 論理的な終端まで読んだあと、残りのバイト数を `TailBytes` に入れる。残りが形式の終端か、その末尾の一部で終わるなら `StaleOverwrite`、それ以外は `Unknown`。終端は `.mate` と `.model` が長さ付き文字列 `end` (`03 65 6E 64`)、`.menu` が引数の数 0 (`00`) で、`.tex` と `.pmat` には無い。`.pmat` の末尾のシェーダー名は形式の一部として読む。
- 長さ付き文字列は `BinaryReader.ReadString` (UTF-8、7 ビット可変長の長さ) で読む。
- 配列の長さがファイルの残りより明らかに大きいときは、確保する前に失敗にする (壊れたファイルで巨大な配列を作らない)。

| 型 | 中身 |
|---|---|
| `TexData` | `Version`、`TextureFormat Format`、`Width`、`Height`、`Rect[] UvRects`、`byte[] Data`。版 1000 は幅と高さを PNG のヘッダーから読む。`ARGB32`、`RGB24`、`DXT1`、`DXT5` 以外は失敗 |
| `MateData` | `Name`、`ShaderName`、`DefMaterialName`、`float? ManualRenderQueue` (`gp03_` のとき)、`List<MateProperty> Properties`、`List<KeyValuePair<string, bool>> Keywords` |
| `MateProperty` | `Kind` (`Tex2D`、`TexNull`、`TexRT`、`Color`、`Vector`、`Float`、`Range`、`TexOffset`、`TexScale`)、`Name`、`TextureName`、`Vector2 Offset`、`Vector2 Scale`、`Vector4 Value`、`float Float` |
| `ModelData` | `Version`、`Name`、`RootBoneName`、`ShadowCastingModeName`、`ModelBone[] Bones` (`Name`、`HasScaleBone`、`ParentIndex`、`LocalPosition`、`LocalRotation`、`Vector3? LocalScale`)、`string[] BoneRefNames`、`Matrix4x4[] BindPoses`、`Vector3[] Vertices`、`Vector3[] Normals`、`Vector2[] Uv`、`Vector2[] Uv2`〜`Uv4` (無ければ null)、`Vector4[] Tangents` (頂点数と一致しなければ null)、`BoneWeight[] BoneWeights`、`int[][] SubMeshTriangles`、`MateData[] Materials`、`int MorphCount`、`bool HasSkinThickness` |
| `MenuData` | `Version`、`Name`、`Category`、`Description`、`IconFile`、`List<MenuAddItem> AddItems` (`ModelFile`、`SlotName`)、`List<MenuMaterialChange>` (`SlotName`、`MaterialIndex`、`MateFile`)、`List<MenuTextureChange>` (`SlotName`、`MaterialIndex`、`PropertyName`、`TexFile`) |
| `PmatData` | `Hash`、`MaterialName`、`RenderQueue` |

- `ModelData` は morph ブロックと SkinThickness も最後まで読む (中身は捨て、件数だけ残す)。そうしないと終端を確かめられない。
- `.menu` の `#if isplugin in X` は、CRC に該当するプラグインが無いので常に偽として `#else` 側を読む。マテリアル番号が数字でない変更 (`mpn=` 形式) は捨てる。
- `.menu` のスロット名の比較は大文字小文字を区別しない。

## Files: ファイル名の索引

```csharp
public sealed class ModFileIndex   // 構築後は変更しない。スレッド間で共有してよい
{
    public IReadOnlyList<string> Roots { get; }
    public string Resolve(string fileName, string nearDirectory);   // 無ければ null
    public IReadOnlyList<string> PathsOf(string fileName);
    public IEnumerable<string> FilesWithExtension(string extension);
}
```

- キーはファイル名だけで、大文字小文字を区別しない (`StringComparer.OrdinalIgnoreCase`)。候補は大文字小文字を無視した順に並べておく。
- 候補が複数あれば、`nearDirectory` とディレクトリのパスが先頭から最も長く一致するものを選ぶ。同じ長さなら並べた順で先のもの。
- `ModFileIndexBuilder.Build(roots)` はワーカースレッドで呼ぶ。たどったディレクトリの実体のパスを覚え、同じ実体は 2 度たどらない。読めないディレクトリは警告を出して飛ばす。

## Catalog: `.menu` の一覧とキャッシュ

```csharp
public sealed class MenuItem          // 一覧の 1 行
{
    public string Path, FileName, Name, Category, Description, IconFile, ModelFile;
    public string Folder;              // ルートからの相対フォルダー。ツリー表示に使う
    public int RootIndex;
}
```

- `MenuCatalogLoader` はワーカースレッドで、索引の `.menu` を全部解析して `MenuItem` の一覧を作る。メインスレッドは結果の参照を差し替えるだけにする。
- キャッシュは `BepInEx\cache\CRC3D3.ModItemExplorer.Plugin\menu.cache` のバイナリで、先頭に形式の版を持つ。1 件はパス、サイズ、更新日時 (UTC の Ticks) と `MenuItem` の値。サイズか更新日時が違うファイルだけ解析し直す。版が違えばキャッシュ全体を捨てる。書き込みは `.tmp` に書いてから置き換える。
- `ModelFile` が無い `.menu` (アイコンだけのものなど) は一覧に出さない。

## Rendering: Unity のオブジェクトを作る層

### マテリアルの規則表

`MaterialRules.For(string shaderName, Func<string, bool> hasShader)` は次の `MaterialRecipe` を返す純粋な関数で、表で書く。`hasShader` は CRC にそのシェーダーがあるかを答える。上の行から順に調べ、CRC の `ChangeURPMaterial` と同じく `Mosaic` を `Outline` より先に見る。

| 元のシェーダー名に含まれる語 | 使うシェーダー | 設定 |
|---|---|---|
| `Mosaic` | `MyURP/MyURPMosaicShader` | 下の共通設定。ただし描画順はシェーダーの既定 |
| `Outline` | `MyURP/MyURPOutlineShader` | 下の共通設定 |
| `CM3D2` を含むその他 | `MyURP/MyURPShader` | 下の共通設定 |
| `Unlit/` で始まり、CRC に同名がある | 元のシェーダーのまま | 描画順は `Transparent` を含めば 3000、それ以外 2000 |
| それ以外 (`Standard`、`lil/*`、NPR など) | `MyURP/MyURPShader` | 共通設定に加えて警告を 1 回出す |

共通設定は CRC の `MaterialConverterURP.ChangeURPMaterial` に合わせる。

- キーワード: `Lightmap` を含めば `_USE_LIGHT_MAP_TEX`、`Cutout` を含めば `_ALPHATEST_ON`、`EzRiflect` を含めば `_USE_REFLECTION_MAP`、`Toony` を含めば `_USE_TOON_RAMP_TEX` を有効にし、同名の float プロパティも 1 にする。含まなければ無効にして 0。
- ブレンド: `Trans` を含めば `_SrcBlend=SrcAlpha`、`_DstBlend=OneMinusSrcAlpha`、`_ZWrite=0`。それ以外は `One`、`Zero`、`_ZWrite=1`。`_ALPHAPREMULTIPLY_ON` は無効。
- 描画順: `Trans` を含めば 3000、`Cutout` を含めば 2450、それ以外 2000。`<マテリアル名>.pmat` が索引にあれば、その値で上書きする。`gp03_` の `ManualRenderQueue` があればそれを使う。
- `.mate` のプロパティは、作ったマテリアルが `HasProperty` で持つものだけを書く。`_HiPow` は `Mathf.InverseLerp(0.001f, 50f, 値)` に変える。`_ZTest2` は CRC の変換と同じく `_ZTest` に写す。
- テクスチャのラップモードは `Clamp`。CRC から借りたテクスチャは共有のアセットなので変えない。

### テクスチャ

```csharp
public sealed class TextureStore : IDisposable
{
    public TextureLease Acquire(ModFileIndex index, string texName, string nearDirectory);   // 見つからなければ null。警告は 1 名につき 1 回
    public void Release(TextureLease lease);
    public int LiveOwnedCount { get; }      // 自前で作って生きている Texture2D の数
    public int LiveBorrowedCount { get; }   // CRC から借りて返していない数
}
```

- キーは解決したパス (CRC のものは `crc:` + 名前)。同じキーは参照数を数えて共有し、0 になったら自前のものは `Object.Destroy`、CRC から借りたものは `GameResource.Release` する。
- 解決の順: `notex.tex` なら null。索引で `Resolve`。無ければ別名表 (`toondress_shadow.tex` → `toondressa_shadow.tex`) を通して `GameResource.ExistsFile` と `GameResource.LoadAsset<Texture2D>`。
- PNG の展開は `new Texture2D(2, 2, RGB24 か RGBA32, mipChain: true)` に `LoadImage(data, markNonReadable: true)`。DXT1 と DXT5 は `TextureResource.CreateTexture2D` と同じ扱い (4 の倍数でなければ RenderTexture 経由で詰め直す)。
- 名前は `MIE:` で始める。リークの数え上げに使う。

### モデル

```csharp
public sealed class ModelInstance : IDisposable
{
    public GameObject Root { get; }                 // 名前は "MIE:<モデル名>"
    public SkinnedMeshRenderer Renderer { get; }
    public Mesh Mesh { get; }                       // 名前は "MIE:<モデル名>"
    public IReadOnlyList<Material> Materials { get; }   // 名前は "MIE:<マテリアル名>"
    public void Dispose();                          // GameObject、Mesh、Material を Destroy し、テクスチャを返す。2 度呼んでもよい
}

public static class ModelLoader
{
    // .menu を読んで ModelInstance を作る。失敗したら作りかけのものを全部片付けて理由を返す
    public static LoadResult LoadFromMenu(string menuPath, ModFileIndex index, TextureStore textures);
    // .menu を通さずに .model だけを組み立てる。実機の検証に使う
    public static LoadResult LoadFromModel(string modelPath, ModFileIndex index, TextureStore textures);
}
```

- ボーンは `new GameObject(name)` で作る。`HasScaleBone` なら `<名前>_SCL_` の子を作り、ボーン参照はそちらを優先する。移植元と同じく、Unity のオブジェクトはすべて生成直後に `Root` の子にして、途中で失敗しても `Root` の Destroy で消えるようにする。
- `SkinnedMeshRenderer` の設定は移植元の `ModelMeshLoader` と同じ (`updateWhenOffscreen`、ライトプローブとリフレクションプローブを切る、モーションベクトル無し)。マテリアルは `sharedMaterials` に入れる。
- `.menu` の最初の `additem` のモデルを使い、同じスロット宛てのマテリアル変更とテクスチャ変更を当てる。
- 解析はワーカースレッドでもできるが、v1 はメインスレッドで同期的に読む (実測で平均 71 ms)。

## Placement: 配置の状態

```csharp
public sealed class PlacedModel
{
    public int Id { get; }                  // プラグインが振る。Undo で作り直しても同じ値
    public string MenuFile { get; }         // ファイル名 (索引のキー)
    public string DisplayName { get; set; }
    public GameObject Wrapper { get; }      // プラグインのルートの子。中身 (ModelInstance.Root) の親
    public ModelInstance Content { get; }
    public AttachTarget Attach { get; }     // null ならワールドに置く
    public bool Visible { get; }
}

public sealed class AttachTarget { public string CharacterGuid; public string BoneName; }

public sealed class PlacementState   // プリセットと履歴に使う。XmlSerializer で書ける
{
    public int Id; public string MenuFile; public string DisplayName; public bool Visible;
    public Vector3 Position; public Vector3 EulerAngles; public Vector3 Scale;  // アタッチ中はボーン基準、それ以外はワールド
    public string AttachCharacterGuid; public string AttachBoneName;
    public Vector3 WorldPosition; public Vector3 WorldEulerAngles;              // アタッチ先が見つからないときの置き場所
}
```

- `PlacementManager` だけが配置の一覧を持ち、作る、消す、選ぶ、Transform を変える、アタッチする、外す、読み直すを行う。UI とギズモと履歴は `PlacementManager` を通してだけ状態を変える。
- `Wrapper` は常にプラグインのルート GameObject の子にする。ゲームのボーンの子にはしない。キャラが消えたときに配置の GameObject が巻き添えで消え、Mesh などが残るのを防ぐため。
- アタッチの追従は `LateUpdate` で行う。ボーン基準のオフセットを正とし、`Wrapper` のワールド姿勢はボーンの姿勢とオフセットから毎フレーム計算する。ギズモで動かしたら、その時点でオフセットを計算し直す。ボーンが見つからなくなったら、最後のワールド姿勢のまま止めて、UI に「アタッチ先なし」と出す。
- キャラは `GameMain.CharacterManager.allCharaList` から `status.guid` で探す。ボーンは `body0.m_trBones` の子孫を名前で探し、見つけたものを覚えておく。
- 選択中のモデルは、マテリアルの `_Color` を元の色と緑 (0.4, 1, 0.4) の間で 1.2 秒周期で往復させる。選択を外したら元の色へ戻す。

### 履歴 (Undo/Redo)

```csharp
public sealed class HistoryEntry { public string Label; public PlacementState[] Before; public PlacementState[] After; }
```

- 1 回の操作で変わったモデルについて、前後の `PlacementState` を記録する。追加なら `Before` が null、削除なら `After` が null。
- 適用は `HistoryReconciler.Plan(現在の状態, 目標の状態)` が作る作成、削除、更新の手順を `PlacementManager` が実行する。`Plan` は純粋な関数でテストする。
- ギズモのドラッグと数値入力は、マウスを離した時点や入力が確定した時点で 1 件にまとめる。上限は 100 件で、古いものから捨てる。

### プリセット

- `BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\Presets\<名前>.xml` に `XmlSerializer` で書く。中身は版と `PlacementState` の配列。`.tmp` に書いてから置き換える。
- 読込は今の配置を全部消して、保存した状態から作り直す。読込も 1 件の履歴にする。

## Gizmo

- `MTEUtils/TransformGizmo.cs` をそのままリンクする。
- `GizmoDriver` が描画と入力を受け持つ。描画は `RenderPipelineManager.endCameraRendering` で、`Camera.main` のときだけ `TransformGizmo.Draw` を呼ぶ。入力は旧 Input API で、プラグインのウィンドウの上ではギズモを掴まない。
- ギズモを掴んでいる間は、ゲームのカメラ操作を止める (MToonMaid の `WindowManager.UpdateCameraControl` と同じ方法)。
- 移動、回転、拡縮の切り替えキーの既定は移植元と同じ `Z`、`X`、`C` で、ウィンドウが開いていてモデルを選んでいるときだけ効く。

## UI

MToonMaid と同じく、MTEUtils の `WindowManagerBase` と `GUIView` を使う。ウィンドウは 1 枚で、タブは次の 4 つ。

1. アイテム: フォルダーのツリー (`GUITreeView`)、検索欄、`.menu` の一覧 (アイコンは見えている行だけ読み込む)。行を押すと、カメラの注視点の地面に置く。
2. 配置: 配置したモデルの一覧 (表示の切り替え、削除)、選択中のモデルの位置、回転、拡縮、アタッチ先 (キャラとボーン)、再読込、Undo と Redo。
3. プリセット: 名前を付けて保存、一覧から読込、削除。
4. 設定: 追加の Mod パス、開閉キー、ギズモの表示。

ウィンドウの開閉キーがゲームの操作に届かないように、MToonMaid の `GameHotkeyGuard` と同じパッチを当てる。

## 検証

1. バイナリ完全性: テストプロジェクトの `CorpusTests` が、環境変数 `MIE_CORPUS` に `;` 区切りで書いたフォルダーの全ファイルを `Formats` で解析する。未処理の例外が 0 件であること、失敗したファイルの集合が `docs/experiments/proto/corpus_scan.py` の失敗の集合と一致すること、`Unknown` の残りの件数を報告することを確かめる。生成した `Mesh` の妥当性 (頂点数、サブメッシュ数、三角形の添字が頂点数未満で 3 の倍数、ボーンウェイトの添字が bones の長さ未満で合計が 1 に近い、bindposes の数が bones と同じ) は、実機でプラグインのデバッグ用の静的メソッドを `eval_csharp` から呼んで確かめる。
2. 描画健全性: 実機で不透明、半透明、カットアウト、アウトラインの代表 Mod を置き、プラグインのレンダラーに `Hidden/InternalErrorShader` が 0 件で、BepInEx のログにエラーが無いこと。
3. 寿命: 置く、動かす、消す、プリセットの保存と復元を繰り返したあと、名前が `MIE:` で始まる `Mesh`、`Material`、`Texture2D`、`GameObject` が 0 件で、`TextureStore` の数が 0 であること。復元した Transform が保存時と一致すること。
