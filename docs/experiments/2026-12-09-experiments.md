# COM3D2 Mod モデル配置プラグインの事前実験

2026-12-09 に、`COM3D2.ModItemExplorer.Plugin` のモデル読み込みと配置だけを CRC 3D 3 へ移すための技術選択を、実機と実 Mod で確かめた。この文書はその記録で、実装の前提になる。

- 実機: CRC 3D 3 (Unity 2022.3.62f2、URP、色空間は Gamma、Direct3D11)。場所は `SceneWorld` の屋外の桟橋。
- コーパス: `W:\COM3D2_5\Mod` (43 GB)。`Mod\CM3D2` は `W:\CM3D2\Sybaris\GameData` へのディレクトリのシンボリックリンクで、C# の `Directory.EnumerateFiles` はこれをたどる。
- 使い捨てのプロトタイプ: [proto/Proto.cs](proto/Proto.cs) を DLL にして、稼働中のゲームへ `Assembly.Load` で読み込み、`eval_csharp` から呼んだ。コーパスの集計は [proto/corpus_scan.py](proto/corpus_scan.py)。

## コーパスの形

`corpus_scan.py` は 4 形式を最後まで読み、論理的な終端と実ファイル長の差を数える。数値は `W:\COM3D2_5\Mod` (シンボリックリンク先を除く) と、リンク先の CM3D2 フォルダーの順に書く。

| 形式 | 件数 | 版 | 読めない件数 | 終端の後ろに残りがある件数 |
|---|---|---|---|---|
| `.tex` | 55,440 / 28,100 | 1000, 1010, 1011 (CM3D2 側に 2000 が 8 件) | 0 / 10 | 0 / 18 |
| `.mate` | 16,378 / 5,325 | 0, 1000, 2000, 2001, 2102 | 5 / 2 | 2,309 / 0 |
| `.model` | 5,678 / 4,415 | 713, 1000, 2000, 2001 | 1 / 1 | 42 / 0 |
| `.menu` | 28,569 / 9,620 | 多数 | 0 / 0 | `bodySize` は全件一致 |

- `.tex` の中身はすべて PNG だった。形式は ARGB32 と RGB24 だけで、DXT1 と DXT5 は 0 件。
- `.model` の頂点数の最大は 65,528 で、16 ビットのインデックスに収まる。ボーン参照、ウェイトの合計、三角形のインデックスに範囲外は無かった。2,324 件が morph ブロックを持つ。
- `.mate` の終端の後ろの残りは、`end` で終わる短いバイト列だった。ツールが短い内容で上書きしたときに、前の内容の末尾が残ったものだ。ゲームの `ImportCM.ReadMaterial` は `end` で読み終えるので影響しない。
- 読めないファイルは、プロパティ型の文字列が壊れた `.mate`、ヘッダーの無い `.model`、版 2000 などの `.tex` だった。ゲームの読み込みでも失敗する。

完了条件の「ストリーム終端一致」は、次の意味で検証する。パーサーは形式の論理的な終端まで読み、ファイル長を超えて読まない。終端の後ろに残りがあれば、`end` で終わる上書きの残りかどうかを判定して件数を報告する。読めないファイルは例外を外へ出さず、理由つきの失敗として返す。その失敗の集合が `corpus_scan.py` の失敗の集合と一致することを確かめる。

## 実験 1: マテリアルとシェーダーの変換方式

### 前提の観察

- CRC の世界の 18,250 マテリアルが `MyURP/MyURPShader` を使っている。
- COM3D2.5 自身の `MaterialConverterURP.ChangeURPMaterial` は、`CM3D2/*` のマテリアルを `MyURP/MyURPShader` か `MyURP/MyURPOutlineShader` へ切り替えている。CRC の `MaterialConverterURP` も同じ切り替えをする。
- `MyURP/MyURPShader` のプロパティ名は CM3D2 のシェーダーと同じだ。`_MainTex`、`_ShadowTex`、`_ShadowRateToon`、`_RimColor`、`_HiTex` があり、アウトライン版は `_OutlineWidth` と `_OutlineColor` を持つ。`_ToonRamp` は無い。
- CRC のビルドには `Universal Render Pipeline/Lit` があり、`Simple Lit` と `Unlit` は `Shader.Find` で見つからない。
- 旧パイプライン用の `Unlit/Texture` と `Unlit/Transparent` は CRC に残っていて、URP でもそのまま描かれる。
- コーパスのシェーダーは `CM3D2/Toony_Lighted_Outline` が 11,902 件で最多だ。続いて `Toony_Lighted_Trans` が 3,818 件、`Toony_Lighted_Outline_Tex` が 3,246 件、`Toony_Lighted_Cutout_AtC` が 2,559 件ある。

### 比較

同じモデルを 3 通りのマテリアルで並べ、ゲームのカメラを動かさずに調査用カメラで撮った。左から A、B、C の順に並べた。

![水飲み器を A、B、C で並べたもの](img/shader-fountain-A-B-C.png)

![アウトラインのバス停と半透明のバスケットゴールを A、B、C で並べたもの](img/shader-outline-trans-A-B-C.png)

| 方式 | 見た目 | 必要なもの | `Hidden/InternalErrorShader` |
|---|---|---|---|
| A: `MyURP/MyURPShader` と `MyURP/MyURPOutlineShader` | 周りの建物と同じ明るさで、アウトラインも出る | 無し。ゲームのシェーダーを `Shader.Find` で取る | 0 |
| B: `Universal Render Pipeline/Lit` | 全体が暗い。バス停は黒くつぶれ、アウトラインが無い | 無し | 0 |
| C: `CRC3D3/MToon10` | A に近く、やや平坦 | `CRC3D3.MToonMaid.Plugin` が読み込むシェーダーか、同じシェーダーバンドルの同梱 | 0 |

A を採る。理由は次の 3 点だ。

- COM3D2.5 がこれらの Mod を描くときと同じ変換になる。
- 配置したモデルが CRC の世界のモデルと同じライティングを受ける。
- ほかのプラグインにもアセットにも依存しない。

C はキャラクターを MToon にしたときに見た目をそろえる用途で、後から選べるようにする余地がある。

### テクスチャ

- 色空間が Gamma なので、sRGB とリニアの区別は描画に影響しない。
- `new Texture2D(2, 2, RGBA32, mipChain: true)` に `LoadImage` すると、1024x1024 で 11 段のミップマップができた。
- `ImportCM.ReadMaterial` と同じく、ラップモードは `Clamp` にする。

### Mod に無い公式テクスチャ

Mod の `.mate` と `.model` から参照される `.tex` のうち、30,652 回分は Mod 内に無かった。大半は COM3D2 の公式トゥーンテクスチャだ。

- CRC の Parts カタログに、COM3D2 と同じ名前の `toon*.tex` が 35 枚ある。`GameResource.LoadAsset<Texture2D>("toongraya1.tex")` で同期的に取れ、名前の大文字小文字は区別しない。取ったテクスチャは `GameResource.Release` で返す。
- `toondress_shadow.tex` は CRC に無く、`toondressa_shadow.tex` がある。この 1 件だけ別名で引く。
- `notex.tex` はテクスチャ無しとして扱う。
- この 3 つの規則で、`.mate` と `.model` の 91% (20,081 / 22,050) で参照がすべて解決する。残りは COM3D2 本体の衣装テクスチャを参照する色替え Mod だ。

## 実験 2: URP でのギズモと選択

- 移植元の単体動作時のギズモは、`Camera.main` に付けた `OnPostRender` から描く。CRC で数えると、381 フレームの間に `OnPostRender` は 0 回、`RenderPipelineManager.endCameraRendering` は 381 回、`OnRenderObject` は 381 回呼ばれた。移植元の描き方では URP でギズモが出ない。
- `endCameraRendering` の中で、`Hidden/Internal-Colored` のマテリアルを `ZTest Always` にして GL で線と三角形を描くと、柵などの手前に描かれた。`Hidden/Internal-Colored` は CRC のビルドにあり、`isSupported` は true だった。

![endCameraRendering から GL で描いた軸](img/gizmo-endCameraRendering.png)

- 当たり判定は画面座標の計算だけで、描画方式に依らない。ギズモの原点の `Camera.WorldToScreenPoint` は (960, 404) で、スクリーンショット上の原点の位置と一致した。`renderScale` は 1 で、`Camera.pixelRect` は画面全体の 1920x1080 だった。
- 旧 Input API の `Input.mousePosition` と `Input.GetMouseButton` は動く。CRC には `Unity.InputSystem` が読み込まれていない。
- 移植元の選択ハイライトは、マテリアルの `_Color` を緑との間で往復させる。`MyURP/MyURPShader` は `_Color` を持つので、そのまま使える。
- `GizmoRenderHack` は COM3D2 本体の `GizmoRender` の掴み判定を止めるためのもので、CRC には要らない。

決定: `TransformGizmo` の当たり判定とドラッグの計算はそのまま移す。描画の呼び出し元だけを、`Camera.main` に限った `endCameraRendering` に替える。

## 実験 3: `.asset_bg` と `.arc` の扱い

### `.asset_bg`

コーパスには 9 件ある。7 件は Unity 5.6.4f1、2 件は Unity 2022.3.62f2 で作られている。

- 5.6.4f1 のバンドルも `AssetBundle.LoadFromFile` で読め、メッシュとテクスチャは使えた。
- ところが、中のシェーダー (`Custom/ykprRimLightSpecular2Shader`、`Custom/ykprUnlit`、`NatsuStage/StageSurface`) は旧パイプライン用で、URP では影だけが描かれた。
- マテリアルを `MyURP/MyURPShader` に替え、`_MainTex` と `_Color` を引き継ぐと見えるようになった。ただし作者のシェーダーの効果は失われる。

![そのままでは影だけ](img/asset-bg-as-is.png)

![MyURP に替えたもの](img/asset-bg-myurp.png)

推奨: 初回のスコープから外す。件数が 9 件と少なく、描画の再現にはシェーダーごとの手当てが要る。

### `.arc`

- Mod フォルダーに `.arc` は 0 件だった。`.arc` があるのは COM3D2 本体の `W:\COM3D2_5\GameData` で、2,639 個、136 GB ある。
- 形式は `warc` で、ディレクトリーは名前のハッシュで引く。中身は `.model` などのファイルや UnityFS のバンドルだ。COM3D2 本体はネイティブの `cm3d2.dll` で読んでいて、C# の実装は無い。
- 配置できる `.menu` (`additem` を持つ 22,502 件) のうち 9,387 件 (42%) は、Mod に無いモデルを参照している。参照先は `dress*` (7,908 件) や `mizugi*` (856 件) などで、公式衣装の色替えだ。

推奨: 初回のスコープから外す。`warc` の読み込みを自作する必要がある。さらに、プラグインが COM3D2 のインストールに依存し、公式データを別の作品で読むことになる。対応するなら、モデル配置とは別の段階で判断する。

## 実験 4: ファイル名の索引と `.menu` の走査

時間はすべて OS のファイルキャッシュが温まった状態の値で、ディスクから初めて読む場合は長くなる。

| 処理 | 件数 | 時間 |
|---|---|---|
| 索引の構築 (`Directory.EnumerateFiles`、シンボリックリンク先を含む) | 166,764 ファイル、158,792 名 | 初回 1,393 ms、2 回目 567 ms |
| `.menu` のヘッダーと `additem`、`icon`、`category` の解析 | 38,189 件 | ワーカースレッドで 3,430 ms |
| 全ファイルの更新日時の取得 | 38,189 件 | 588 ms |
| キャッシュの書き込み (7.2 MB) | 38,189 件 | 49 ms |
| キャッシュの読み込み | 38,189 件 | 30 ms |
| キャッシュの検証 (更新日時の比較) | 38,189 件 | 611 ms |

- 最初の走査をメインスレッドで実行したら、ゲームが 17 秒以上止まり、ブリッジの呼び出しがタイムアウトした。2 回目にワーカースレッドで実行した値が上の 3,430 ms だ。走査は必ずワーカースレッドで行う。
- 同じファイル名は 2,641 名で重複していた。大文字小文字だけが違う名前は 2 組だった。
- `.mate` と `.model` からの `.tex` の参照のうち、3,914 件は候補が複数ある。並べ替えた先頭を採る規則と、参照元のフォルダーにパスの最も長く一致するものを採る規則とでは、1,858 件で選ぶファイルが変わり、そのうち 102 件は中身が違う。後者の規則を採る。
- 1 モデルあたりの読み込み時間は、無作為に選んだ 206 件で平均 71 ms だった。PNG の展開とミップマップの生成を含む。206 件のうち 205 件が成功した。失敗した 1 件は、終端の後ろに 9,039 バイトの残りがある `.tex` を厳密に弾いたものだ。
- 205 件を配置して消したあと、プロトタイプが作った `Mesh`、`Material`、`Texture2D` は 0 件に戻った。

## 設計の出発点

- 純粋なパーサー (Unity に依存しない) と、Unity のオブジェクトを作る層を分ける。パーサーはテストプロジェクトからコーパス全体に対して実行し、完了条件 1 の検証に使う。
- マテリアルの変換は、シェーダー名から `MyURP` のシェーダー、キーワード、ブレンド、描画順を引く表にする。
- テクスチャは解決したパスごとに参照数を数えて共有する。CRC のカタログから借りたものは `GameResource.Release` で返す。
- 走査と索引の構築はワーカースレッドで行い、`.menu` の解析結果はファイルの更新日時をキーにキャッシュする。
- 移植しないもの: `GizmoRenderHack`、`NprShaderLoader`、`RuntimeAssetReload`、MotionTimelineEditor と SceneCapture との連携 (`*Client.cs`、`MTEHack/*`)、`.asset_bg` と MyRoom と Prefab の配置。
