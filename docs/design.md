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
| シーンの切り替え | `SceneManager.sceneLoaded` が `LoadSceneMode.Single` で来たら、配置を全部消して資源を解放し、履歴も消す |

## 層と依存の向き

依存は上から下へだけ向く。`Formats`、`Catalog`、`Placement/State` の純粋な部分は UnityEngine の構造体 (`Vector3`、`Quaternion`、`Color`、`Matrix4x4`、`BoneWeight`、`Rect`、`TextureFormat`) だけを使い、`UnityEngine.Object` を作らない。この部分はテストプロジェクトから実機なしで動かせる。

```
UI ── Gizmo ── Placement ── Rendering ── Formats
 │                │            │
 │                └────────────┴── Files
 └── Catalog ── Files, Formats
```

`UI/Rules` (数値の入力を履歴 1 件にまとめる範囲、回転の欄に出すオイラー角) も UnityEngine の構造体だけを使い、テストプロジェクトから動かす。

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
    public int Id { get; }                  // プラグインが振る。Undo やプリセットで作り直しても同じ値
    public string MenuPath { get; }         // 選んだ .menu のフルパス
    public string DisplayName { get; }
    public bool Visible { get; }
    public Vector3 Position { get; }        // アタッチ中はボーン基準、それ以外はワールド
    public Quaternion Rotation { get; }
    public Vector3 Scale { get; }
    public AttachTarget Attach { get; }     // null ならワールドに置く
    public bool AttachTargetMissing { get; }   // アタッチ先が見つからず、最後の姿勢で止めている
    public GameObject Wrapper { get; }      // プラグインのルートの子。中身 (ModelInstance.Root) の親
    public ModelInstance Content { get; }   // 読み込めていなければ null
    public string LoadError { get; }        // Content が null の理由
    public PlacementState CaptureState();
}

public sealed class AttachTarget { public string CharacterGuid { get; } public string BoneName { get; } }

public sealed class PlacementState   // 配置の正の値。プリセットと履歴に使う。XmlSerializer で書ける
{
    public int Id; public string MenuPath; public string DisplayName; public bool Visible;
    public Vector3 Position; public Quaternion Rotation; public Vector3 Scale;  // アタッチ中はボーン基準、それ以外はワールド
    public string AttachCharacterGuid; public string AttachBoneName;          // どちらも null ならワールド
    public Vector3 BonePosition; public Quaternion BoneRotation;              // アタッチ先のボーンの最後のワールド姿勢
}
```

- 正は各配置の `PlacementState` で、`Wrapper` の Transform は値を変えるたびと `LateUpdate` でそこから作る。Transform から読み戻して状態にはしない。Unity は `localRotation` に入れた四元数を正規化し直すので、読み戻すと最大 3 ULP ずれ、読み戻した値を入れ直してもまたずれることがある (実測は [runtime-report.md](experiments/runtime-report.md) の「配置の寿命」)。
- 回転は四元数で持つ。オイラー角を経由すると 97% の値でビットが変わる (符号が反転した同じ回転を含む)。四元数の 4 つの float は XML を通してもビット単位で戻る。
- `Wrapper` は常にプラグインのルート GameObject `CRC3D3.ModItemExplorer.Plugin` の子にし、ゲームのボーンの子にはしない。キャラが消えたときに配置の GameObject が巻き添えで消え、Mesh などが残るのを防ぐため。ルートは最初の配置で作って `DontDestroyOnLoad` にし、原点から動かさない (だから `Wrapper` のローカル値がワールドの値になる)。外から破棄されていたら次の配置で作り直す。
    - ルートが CRC のシーンの切り替えで消えないことは実機で確かめた。セーブの読込とタイトルへの戻り (`GameSessionManager.ReturnToTitle`) のどちらでも、`DontDestroyOnLoad` の GameObject、BepInEx の管理 GameObject の子、`HideFlags.DontSave` の GameObject は残り、シーンの GameObject は消えた。CRC が BepInEx の管理 GameObject を壊すのは起動中 (ワークスペースの CLAUDE.md の記録) で、プラグインのルートを作るのはタイトルを抜けてからなので、いちばん単純な `DontDestroyOnLoad` にした。
- 外から `Wrapper` か中身の GameObject が破棄されたら、`LateUpdate` で見つけて、その配置の Mesh と Material を破棄し、テクスチャを返して一覧から外す (警告を 1 行出す)。`ModelInstance.Dispose` は GameObject が無くても Mesh、Material、テクスチャを片付ける。
- 選択は `SelectedId` と `SelectionChanged` だけを持つ。選択中のモデルを光らせるのは UI の側 (`SelectionHighlight`) で、ウィンドウを開いている間だけ、マテリアルの `_Color` を元の色と緑 (0.4, 1, 0.4) の間で 1.2 秒周期で往復させる。元の色は光らせ始めるときに控え、選択、中身 (`Content`) のどちらかが変わったとき、ウィンドウを閉じたときに、`SelectionChanged` と `Changed` の中ですぐ書き戻す。色は `PlacementState` に無いので、履歴とプリセットには入らない。

### PlacementManager

`Plugin.Placements` で引く。メインスレッドだけで使う。

```csharp
public sealed class PlacementManager : IDisposable
{
    public IReadOnlyList<PlacedModel> Placements { get; }   // Id の順
    public int SelectedId { get; }                           // 0 は選択なし
    public bool CanUndo { get; }
    public bool CanRedo { get; }
    public event Action Changed;            // 配置の増減、値、読み込みの結果、アタッチ先なし、履歴のどれかが変わった
    public event Action SelectionChanged;

    public PlacedModel Find(int id);
    public PlacementState[] CaptureStates();
    public PlacedModel Add(string menuPath, string displayName, Vector3 point, Quaternion rotation, out string error);
    public bool Delete(int id);
    public void DeleteAll();
    public void Select(int id);
    public bool SetPose(int id, Vector3 position, Quaternion rotation, Vector3 scale);       // 配置の基準 (ボーンかワールド) の値
    public bool SetWorldPose(int id, Vector3 position, Quaternion rotation, Vector3 scale);  // ギズモ用。ワールドの値
    public bool SetVisible(int id, bool visible);
    public bool Attach(int id, AttachTarget target, out string error);   // null で外す
    public bool Reload(int id, out string error);
    public void ReplaceAll(IEnumerable<PlacementState> states, string label);   // プリセットの読込
    public void BeginChange(string label);
    public void CommitChange();
    public bool Undo();
    public bool Redo();
    public void Clear();          // シーンの切り替えで呼ぶ。履歴も消す
    public void LateUpdate();
}
```

- `PlacementManager` だけが配置の一覧を持つ。UI、ギズモ、履歴は `PlacementManager` を通してだけ状態を変える。
- `Add` は、読み込んだモデルのレンダラーの bounds の底面の中心が `point` に来るように根元を置く。`.menu` のメッシュは体の座標で作られていて (チョーカーは根元の 1.4 m 上にある)、根元を `point` に置くと見えない場所に出るため。読み込めなければ何も足さずに理由を返す。
- `SetWorldPose` はギズモが `Wrapper` を動かしたあとに呼ぶ。アタッチ中は、`LateUpdate` で覚えたボーンの姿勢を基準にオフセットを計算し直す。
- `Attach` は今のワールドの姿勢を保ってオフセットを計算する。外すときも今のワールドの姿勢を保つ。ボーンが見つからなければ何もせずに理由を返す。
- 読み込めない `.menu` (Mod の一覧を読み込み中、ファイルが無い、壊れている) は、履歴とプリセットから作るときは状態だけを持つ空の配置にし、`LoadError` に理由を入れる。Mod の一覧が作り直されたら空の配置を読み直す。プリセットを読んで保存し直したときに、読めなかった配置が消えないようにするため。
- `Reload` は先に今の中身を片付けてから `.menu` を読み直す。ほかの配置と共有していないテクスチャもファイルから読み直される。読み込めなければ中身を空にして理由を返す。状態と履歴は変えない。
- `.menu` はフルパスのファイル名とフォルダーで索引を引く (`ModFileIndex.Resolve(ファイル名, フォルダー)`)。そのパスに今もあればそのファイル、無ければ同名で最も近いフォルダーのものになる。

### アタッチ

- 追従は `LateUpdate` で行う。ボーン基準のオフセット (`Position`、`Rotation`) を正とし、`Wrapper` のワールド姿勢はボーンの姿勢とオフセットから毎フレーム計算する。描画の直前に測った誤差は座標の float の刻み (7.6e-6 m) と同じ大きさで、`LateUpdate` のあとにボーンを動かす処理は無かった。
- ボーンの位置と回転だけを受け継ぎ、拡縮は受け継がない。CRC のボーンは体型で軸ごとに違う倍率 (実機の頭のボーンの `lossyScale` で 0.93〜1.04) を持っていて、受け継ぐと小物が歪むため。だから `Scale` はアタッチ中もワールドの拡縮になる。
- キャラは `GameMain.CharacterManager.allCharaList` から `status.guid` で探す。ボーンは `body0.m_trBones` の子孫を名前で深さ優先に探す。`TBody.GetBone` は体のボーン 345 本だけの辞書で、衣装のボーンを引けないので使わない。見つけたキャラとボーンを覚えておき、ボーンが破棄されるか、そのキャラの `status.guid` が変わったら探し直す。見つからない間は 1 秒ごとに探し直す。
- ボーンが見つからない間は、最後に見たボーンの姿勢 (`BonePosition`、`BoneRotation`) を基準に置いたまま止め、`AttachTargetMissing` を立てる。`SetPose` もその姿勢を基準にする。最後の姿勢は状態に入るので、アタッチ先のいないシーンでプリセットを読んでも保存したときの場所に出る。

### 追加の位置

`SpawnPoint.Default()` は「追加」で置く既定の位置を返す。

- ゲームのカメラが対象を回っている間 (`GameMain.MainCamera.cameraType == Target`) は、注視点 `targetPosition` を使う。三人称の肩越しでは主人公の頭の高さで肩の横にある。
- 回っていない間 (`Free`) は `targetPosition` が原点 (0, 0, 0) のままで意味を持たない。CRC の一人称 (`CrcMove.FPSCamera`) がこれに当たる。このときは視線の 1.5 m 先 (`BackGround` 層の壁があればその 0.1 m 手前) を注視点にする。
- 注視点の 0.3 m 上から下へ 2.8 m まで、ゲームが床の判定に使うのと同じく `BackGround` 層のトリガーでないコライダーを探し、当たればそこを返す。当たらなければ注視点を返す。範囲を区切るのは、床にコライダーの無い部屋 (6F の自室など) で下の階の壁まで 20 m 落ちるのを防ぐため。

### 履歴 (Undo/Redo)

```csharp
public sealed class HistoryEntry
{
    public string Label { get; }
    public IReadOnlyList<PlacementState> Before { get; }   // 変わった配置の操作前。足した配置は含まない
    public IReadOnlyList<PlacementState> After { get; }    // 変わった配置の操作後。消した配置は含まない
}
```

- `PlacementManager` の操作はどれも `BeginChange` と `CommitChange` で囲まれる。`BeginChange` で全配置の状態を控え、`CommitChange` で `HistoryReconciler.Diff` が変わった配置だけの `HistoryEntry` を作る。何も変わっていなければ積まない。入れ子にしてよく、いちばん外側の `CommitChange` で 1 件になる。ギズモのドラッグと数値入力は、UI がマウスを押した時点と離した時点 (入力の確定) をこの対で囲んで 1 件にまとめる。開いている間は `Undo` と `Redo` をしない。
- 適用は、`HistoryReconciler.Plan(その履歴の Id の今の状態, Before か After)` が作る削除、作成、更新の手順を `PlacementManager` が行う。`.menu` が変わった Id は消して作り直す。比べるのはボーンの姿勢以外の値で、ボーンの姿勢は毎フレーム変わるので比べない。`Diff` と `Plan` は純粋な関数でテストする。
- 上限は 100 件で、古いものから捨てる。新しい操作を積むと Redo の分は捨てる。

### プリセット

```csharp
public sealed class PresetStore   // Plugin.Presets
{
    public IReadOnlyList<string> Names();
    public string Save(string name, IEnumerable<PlacementState> states);       // 失敗したら理由
    public PlacementState[] Load(string name, out string error);
    public string Delete(string name);
}
```

- `BepInEx\plugins\CRC3D3.ModItemExplorer.Plugin\Presets\<名前>.xml` に `XmlSerializer` で書く。根は `PlacementPreset` で、版 (`Version`、今は 1) と `PlacementState` の配列を持つ。`.tmp` に書いてから置き換える。`Quaternion.eulerAngles` は読み書きできるプロパティなので `XmlAttributeOverrides` で外し、x、y、z、w だけを書く。
- `.menu` は選んだファイルのフルパスで書く。読むときは `ModFileIndex.Resolve(ファイル名, そのフォルダー)` で引くので、同じ場所にあればそのファイル、動かしたり別の PC で読んだりして無ければ同名で最も近いフォルダーのものになる。ファイル名だけで持つと、同名の `.menu` が複数あるときに一覧で選んだものと違うものが置かれるため、フルパスにした。
- 名前はファイル名に使える文字だけで、前後の空白と末尾の `.` は使えない。
- 読込では、版、Id が正で重複しないこと、`MenuPath` があること、位置と拡縮が有限であること、回転の長さが 1 に近いこと (二乗が 1 から 1e-3 以内) を確かめ、どれかが違えばファイル全体を読まずに理由を返す。アタッチ先のキャラとボーンの片方だけがあれば、ワールドに置いたものとして読む。
- 読込は `ReplaceAll` で今の配置をすべて置き換え、1 件の履歴にする。同じ Id で同じ `.menu` の配置は読み直さずに値だけを更新する。

## Gizmo

- `MTEUtils/TransformGizmo.cs` をそのままリンクする。
- `GizmoDriver` が描画と入力を受け持ち、ウィンドウを開いている間だけ働く。描画は `RenderPipelineManager.endCameraRendering` で、`Camera.main` のときだけ `TransformGizmo.Draw` を呼ぶ。入力は旧 Input API。
- 配置ごとに `TransformGizmo` を 1 つ持ち、対象は `Wrapper`、大きさは移植元と同じ `sizeScale = 0.5`。どの配置に出すかは設定の `gizmoVisibility` (`Hidden`、`Selected`、`All`。既定は移植元と同じ `All`) で決め、非表示の配置には出さない。
- シーンで選べるのはギズモだけで、移植元と同じく、左ボタンを押した点がどれかのギズモの上なら掴み、その配置を選ぶ。選択中のギズモを先に調べる。何も無い所を押しても選択は変えない。カーソルがプラグインのウィンドウの上にあるときは掴まない。
- 掴んだら `PlacementManager.BeginChange`、動かすたびに `SetWorldPose(id, wrapper.position, wrapper.rotation, wrapper.localScale)`、離したら `CommitChange` で、1 回のドラッグを履歴 1 件にする。アタッチ中の配置は `LateUpdate` で `Wrapper` を状態から置き直すので、ギズモの変更はかならず `SetWorldPose` を通す。
- ギズモを掴んでいる間とカーソルがウィンドウの上にある間は、ゲームのカメラ操作 (`CameraMain.inputEnabled`) と uGUI の `EventSystem` を止める (MToonMaid の `WindowManager.UpdateCameraControl` と同じ方法)。
- 移動、回転、拡縮の切り替えキーの既定は移植元と同じ `Z`、`X`、`C` で、ウィンドウが開いていて配置を選んでいて、入力欄に打っていない間だけ効く。キーは設定ファイルの `gizmoMoveKey`、`gizmoRotateKey`、`gizmoScaleKey` で変えられる。軸の向き (ローカルとワールド) は「配置」タブで切り替える。

## UI

MToonMaid と同じく、MTEUtils の `WindowManagerBase`、`DockableWindowBase`、`GUIView`、`GUITreeView`、`GUIComboBox`、`KeyBind` を使う。ウィンドウ (`ExplorerWindow`、タイトル `ModItemExplorer`) は 1 枚で、タブは次の 4 つ。どのタブにも、Mod の一覧の状態 (読み込み中の件数、失敗の理由) と、最後の操作の結果や失敗の理由を日本語で出す。

1. アイテム: フォルダーのツリー (`GUITreeView`)、検索欄、`.menu` の一覧。
    - 一覧は選んだフォルダーの子孫を、検索欄の語 (`MenuCatalog.Search`) で絞る。検索は打ち終わって 0.3 秒たってから行う。行は見えている分だけ描く。
    - アイコンは `IconCache` が描いた行の分だけ読む。1 フレームに 4 ms まで読み、読めていない行は次のフレームで読む。Repaint で描かなかった行のアイコンは捨てるので、スクロールで外れたとき、ほかのタブにしたとき、一覧が作り直されたとき、ウィンドウを閉じたときに解放され、持つ数は見えている行の数で頭打ちになる。名前は `MIE-icon:` で始め、配置のリークの数え上げ (`MIE:`) と分ける。
    - 行を押すと `SpawnPoint.Default()` に置いて選ぶ。読み込みはメインスレッドを止める (重い Mod で 1.8 秒) ので、押したフレームには「読み込み中です」を描くだけにして、その表示を Repaint で 1 度描いた次のフレームで読み込む。
2. 配置: 元に戻す、やり直す、すべて削除 (履歴で戻せるので確認は出さない)、ギズモの移動、回転、拡縮と軸の向き、配置の一覧 (表示の切り替え、選択、削除)、選んだ配置の位置、回転、拡縮、アタッチ先 (キャラとボーン)、アタッチ先なしの表示、読み直し。
    - 回転は四元数で持つ。欄にはオイラー角を出すが、四元数からオイラー角へ戻すと同じ向きの別の表し方 (実機で (100, 30, 0) が (80, 210, 180)) に変わるので、欄で入れた値とそれから作った四元数を `EulerDisplay` が覚え、四元数がビット単位で同じ間は入れた値を出す。ギズモや Undo で変わったら四元数から計算し直す。
    - 数値の欄の 1 回の入力を履歴 1 件にする範囲は `EditSession` が決める。ラベルのドラッグはマウスを離すまで、打ち込みは同じ欄にキーボードのフォーカスがあってクリックの無い間。選択が変わったとき、タブを変えたとき、ほかの操作をしたとき、ウィンドウを閉じたときにも確定する。リセットのボタンは 1 回で 1 件。
    - アタッチ先のキャラは `allCharaList` のうち、シーンに出ていて `body0.m_trBones` のあるキャラで、名前は `status` の `lastName` と `firstName` (無ければ guid の先頭) で出す。ボーンは移植元の 19 か所 (頭、首、胸、手など) から選ぶ。名前で引けることは CRC のメイドで確かめた (男性には `Mune_L`、`Mune_R` が無い)。
3. プリセット: 名前を付けて保存 (同じ名前なら上書き)、一覧から読込、削除。削除は消えたら戻せないので、もう 1 度押して確かめる。
4. 設定: 追加の Mod フォルダー (足す、外す。フルパスで、あるフォルダーだけ。変えたら `ModLibrary.Reload()`)、開閉キー (`ToggleKeyRule` で読めるものだけ)、ギズモを出す配置。`PluginConfigStore` に書く。

入力の扱い:

- ウィンドウの開閉キーがゲームの操作に届かないように、MToonMaid の `GameHotkeyGuard` と同じパッチを `CRC.InputManager` の `GetKey`、`GetKeyDown`、`GetKeyUp` に当てる。
- ウィンドウの入力欄に打っている間は、すべてのキーをゲームに届かせない。CRC の移動 (WASD) は `InputManager` を通らず `Scourt.Utility.InputUtility.GetKey` から `Input.GetKey` を呼ぶので、`InputUtility` の `GetKey`、`GetKeyDown`、`GetKeyUp` (KeyCode 版) にもパッチを当てる。`InputManager` もこれを通る。
- 「入力欄に打っている」は、最後にマウスのボタンを押したのがプラグインのウィンドウの上で、`GUIUtility.keyboardControl` が 0 でない間とする。ウィンドウの外を押したら、ウィンドウの入力欄からキーボードのフォーカスを外す (外さないと、ゲームで WASD を押すと検索欄にも文字が入る)。Enter でも外す。
- フィールドの移動中にゲームがロックするカーソルは、MToonMaid と同じくウィンドウの表示中だけ外す (`FieldCursorRule`)。
- ウィンドウの位置と大きさは保存しない。開くたびに前の位置で出て、ゲームを起動し直すと画面の中央に戻る。

## 検証

1. バイナリ完全性: テストプロジェクトの `CorpusTests` が、環境変数 `MIE_CORPUS` に `;` 区切りで書いたフォルダーの全ファイルを `Formats` で解析する。未処理の例外が 0 件であること、失敗したファイルの集合が `docs/experiments/proto/corpus_scan.py` の失敗の集合と一致すること、`Unknown` の残りの件数を報告することを確かめる。生成した `Mesh` の妥当性 (頂点数、サブメッシュ数、三角形の添字が頂点数未満で 3 の倍数、ボーンウェイトの添字が bones の長さ未満で合計が 1 に近い、bindposes の数が bones と同じ) は、実機でプラグインのデバッグ用の静的メソッドを `eval_csharp` から呼んで確かめる。
2. 描画健全性: 実機で不透明、半透明、カットアウト、アウトラインの代表 Mod を置き、プラグインのレンダラーに `Hidden/InternalErrorShader` が 0 件で、BepInEx のログにエラーが無いこと。
3. 寿命: 置く、動かす、消す、プリセットの保存と復元を繰り返したあと、名前が `MIE:` で始まる `Mesh`、`Material`、`Texture2D`、`GameObject` が 0 件で、`TextureStore` の数が 0 であること。復元した Transform が保存時と一致すること。実機で `RuntimeChecks.StartLifecycle` を回して確かめ、名前に頼らない突き合わせとしてシーン全体の `Material` と `Texture2D` の数が始める前に戻ることも見る。配置があるままシーンを切り替えたあとも 0 件であること。
4. ウィンドウを通した操作: 実機で `RuntimeChecks.StartUiCycle` を回す。ウィンドウを開いたまま `StartLifecycle` を回し、続けて一覧からの追加、ギズモのドラッグ、数値の入力、Undo と Redo、プリセットの保存と読込、全削除を繰り返して、ウィンドウを閉じた次のフレームで、`MIE:` と `MIE-icon:` の数、`TextureStore` と `IconCache` の数が 0 で、シーン全体の `Material` と `Texture2D` の数が始める前に戻ること。選択を外したあとのマテリアルの `_Color` が、別に読み込んだ同じモデルの色とビット単位で同じこと。ギズモのドラッグと 3 回の打ち込みが、それぞれ Undo 1 回で戻ること。読み込み中の表示を描いたフレームより後に読み込みが始まること。
