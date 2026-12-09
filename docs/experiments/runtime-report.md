# 実機での組み立てと描画の確認

2026-12-09 に、`Rendering`・`Library`・`RuntimeChecks` を配備した CRC 3D 3 で、設計書の「検証」の 1 (Mesh の妥当性)、2 (描画健全性)、3 (寿命のうち配置と片付け) を確かめた。

- 実機: CRC 3D 3 (Unity 2022.3.62f2、URP、Gamma)。セーブ 000 (2026-12-08 22:57) を読み込み、`SceneWorld` の室内で確かめた。セーブはしていない。
- Mod フォルダー: `D:\CRC 3D 3\Mod` (無かったのでプラグインが作った。空) と、設定の `extraModRoots` に足した `W:\COM3D2_5\Mod`。
- 呼び出しはすべて devbridge の `eval_csharp` から `CRC3D3.ModItemExplorer.Plugin.RuntimeChecks` の静的メソッドを呼んだ。

## 一覧の読み込み

| 項目 | 値 |
|---|---|
| 索引 | 166,764 ファイル (ルート 2 つ) |
| `.menu` | 38,189 件を解析し、31,176 件が一覧に載った (`corpus-report.md` と一致) |
| 初回 (キャッシュ無し) | ワーカースレッドで実行。18,519 / 38,189 件の時点で `Status()` の eval が 44 ms で返り、メインスレッドは止まっていなかった |
| 2 回目 (キャッシュあり) | 起動してタイトルを抜ける前に `Ready` になっていた |

## Mesh の妥当性

`RuntimeChecks.StartValidateModels` で、索引の `.model` をパスの順に並べて全件を組み立てた。1 件ごとにマテリアルとテクスチャまで作り、生成した `Mesh` を確かめてから `Dispose` した。

確かめたこと:

- `vertexCount` が `.model` の頂点数と等しい
- `subMeshCount` が `.model` のサブメッシュ数と等しい
- 各サブメッシュの添字の数が 3 の倍数で、`.model` と等しく、すべて `vertexCount` 未満
- `bindposes.Length == bones.Length`
- ボーンウェイトの数が頂点数と等しく、添字が `bones.Length` 未満で、ウェイトの合計が 1 から 1e-2 以内

| 項目 | 件数 |
|---|---|
| `.model` (シンボリックリンク `Mod\CM3D2` の先を含む) | 10,093 |
| 組み立てて Mesh も正しい | 10,091 |
| 解析の失敗 | 2 |
| 組み立ての失敗 | 0 |
| 未処理の例外 | 0 |
| Mesh の不正 | 0 |
| 所要時間 (1 フレームに 250 ms ずつ) | 575 秒 |

解析に失敗した 2 件は、`corpus-report.md` の `.model` の失敗 2 件と同じファイルで、理由も同じだった。

- `CM3D2\etc\背景MOD_近世ヨーロッパ王宮内の宮廷図書館\…\scene_library_plunksaar.model`: ファイルの終端を越えて読もうとした (位置 4346)
- `etc\A027_寄り道フェイス_イレイナace_IL20201207.model`: ヘッダーが `CM3D2_MESH` でない (中身は ZIP)

数字は最後に配備した DLL (接線の計算順を直した版) のもの。直す前の DLL でも 0〜5,085 件目まで同じ確認をして、解析の失敗 1 件 (上の 1 件目) 以外はすべて通っていた。

## 描画健全性

代表の `.menu` を室内のカメラの前に置き、ゲームのカメラを動かさずに、`Camera.CopyFrom(Camera.main)` で作った調査用カメラで撮った。小物は床から浮かせたり、大きいものは下げたりして、レンダラーの bounds が画面に入るように動かした。

| 種類 | `.menu` | マテリアル |
|---|---|---|
| 不透明 | `BG\水飲み器\MOD\水飲み器\ck_水飲み器.menu` | `MyURP/MyURPShader` ×5、描画順 2000 |
| 不透明 | `ラフィーさん\Papillon Furniture Set\Mod\Papillon Table\PapillonTable_Rose_i_.menu` | `MyURP/MyURPShader`、2000 |
| アウトライン | `BG\2206_道路小物セット2\2206_bus_stop\menu\2206_bus_stop_i_.menu` | `MyURP/MyURPOutlineShader` ×2、2000 |
| アウトライン | `餅月\Motizuki Hair Set Vol.3\motizuki_hair_f003ACC\menu\motizuki_hair_f003acckami_i_.menu` | `MyURP/MyURPOutlineShader`、2000 |
| 半透明 | `BG\すとりーとせっと\2206_bsk_g\menu\2206_bsk_g_i_.menu` | アウトライン ×2 (2000) と `MyURP/MyURPShader` ×2 (3000) |
| 半透明 | `通行人B\泡泡2\泡泡2\設置用\accnip_awa2_i_.menu` | `MyURP/MyURPShader`、3000 |
| 半透明 | `ラフィーさん\Object Set\Mod\Water Gun\W_Gun-tex _2.menu` | `MyURP/MyURPShader`、3000 |
| カットアウト | `鮭弁\スケベメイドセット\16_デビルスケベメイド\チョーカー\SKB_maid_16_accKubiwa_i_.menu` | `MyURP/MyURPShader`、2450、`_ALPHATEST_ON` |
| カットアウト | `etc\ジオラマセット・フルキット\ジオラマセットVol.4\背景\背景\menu\nmsk_BG_haikei_04_z3_i_.menu` | `MyURP/MyURPShader`、2450、`_ALPHATEST_ON` |
| Unlit | `かなめ\kb-小鳥遊ホシノ\ヘイロー\menu\kb-Hoshino_acchat_i_.menu` | `Unlit/Texture` のまま、2000 |

最後に配備した DLL でも 10 体を同時に置き直して撮った (下の 1 枚目)。どちらの DLL でも、10 体を置いた状態で `Census()` は `errorShaderRenderers=0` だった。`Hidden/InternalErrorShader` のマテリアルも、`isSupported` が false のシェーダーも無い。置いている間と片付けた後の BepInEx のログに、エラーと例外は 1 行も無かった (警告は Mod に無い COM3D2 本体のテクスチャの名前だけ)。

![10 体のうち背景以外の 9 体を部屋に並べたもの](img/runtime-all.png)

左から水飲み器、バスケットゴール (半透明の板と網)、花のテーブル飾り、髪飾り (柱の根元の輪)、ベンチと標識と屋根のバス停。手前は左からチョーカー、泡、ヘイロー、水鉄砲。

![水飲み器、Papillon Table、バス停、髪飾り](img/runtime-opaque-outline.png)

左の壁際が水飲み器、手前の花がテーブル飾り、奥がバス停 (ベンチ、柱、標識)。標識の縁にアウトラインが出ている。髪飾りはベンチの手前の細い輪。

![バスケットゴールと水鉄砲と泡](img/runtime-transparent.png)

バスケットゴールの板と網が半透明で、奥の窓が透けて見える。右下が水鉄砲、左下が泡。

![チョーカーとヘイロー](img/runtime-cutout-unlit.png)

左がチョーカー (レースの切り抜き)、右が `Unlit/Texture` のヘイロー。

![ジオラマの背景](img/runtime-cutout-background.png)

ジオラマの背景は 31 m の円筒で、部屋に入らないので離れた場所に置き、中心から撮った。空の部分が切り抜かれ、CRC の空が見えている。ぼやけて見えるのは、円筒に対してテクスチャの解像度が低いためと見られる (確かめていない)。

## 寿命

| 時点 | `Census()` |
|---|---|
| 10 体を置いた状態 | `mesh=10 material=18 texture2D=22 gameObject=10 texOwned=22 texBorrowed=0` |
| `ClearPlaced()` の次のフレーム | すべて 0 (最後の DLL では `frame=4544`) |
| 全 `.model` の確認の途中 (フレームの合間) | すべて 0 |
| 全 `.model` の確認の後 | すべて 0 (`frame=2541`) |

## 気づいたこと

- CRC のカタログから借りるテクスチャは、MyURP のシェーダーが持つプロパティにだけ読むので、多くは使われない (`_ToonRamp` は MyURP に無い)。`_ShadowRateToon` の `toonskin_shadow.tex` などが借りられ、使い終わると `texBorrowed` は 0 に戻った。
- テクスチャの重いモデルは、1 体の組み立てに 2 秒近くかかる。`CM3D2\etc\フィッシュル(原神)\ワンピース\yukukanezamadefeixieer_onep_z1.model` は 32 枚、計 3.7 億画素のテクスチャを持ち、1.8 秒かかった。PNG の展開とミップマップの生成がメインスレッドで走るためで、配置の UI では読み込み中の表示か、展開の非同期化が要る。
- シェーダーの代用の警告は `Legacy Shaders/Diffuse` と `Transparent/Diffuse` の 2 種類だけだった。`.model` に埋め込まれたマテリアルは、ほぼすべて `CM3D2/*` か `Unlit/*` を使っている。
- 1 回の `eval` で 400 件を続けて組み立てたら、1 フレームに 13 秒以上かかってブリッジがタイムアウトし、プロセスの使用メモリが 10 GB まで増えた。`Object.Destroy` はフレームの終わりまで遅れるので、1 フレームで作ったテクスチャが全部同時に生きているためだ。`StartValidateModels` は 1 フレームに決めた時間だけ進めるので、この山ができない。プラグインの通常の使い方 (1 体ずつ置く) では起きない。
- Mod に無く CRC にも無いテクスチャは、名前ごとに 1 回だけ警告を出す。全件の確認で出た警告は 1,071 件で、`dress*`・`Pants*` など COM3D2 本体の衣装テクスチャを参照する色替え Mod が大半だった。
