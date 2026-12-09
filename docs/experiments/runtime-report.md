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

# 配置の寿命の確認

2026-12-09 に、`Placement` (配置の状態、アタッチ、Undo/Redo、プリセット、シーンの切り替えの片付け) と `RuntimeChecks.StartLifecycle` を配備した CRC 3D 3 で、設計書の「検証」の 3 (寿命) を確かめた。

- DLL: SHA-256 `d7807f7d1dbb20fac6003bc2caeadf75b67e792309b875c954c25fa06fdb043a` (ビルドと配備先で一致)
- セーブ 000 (2026-12-08 22:57) を読み込み、`SceneWorld` の 6F の自室で確かめた。カメラは三人称の肩越し (`TPS_Shoulder`)、主人公は内海 新。セーブはしていない。
- 呼び出しはすべて devbridge の `eval_csharp` から `CRC3D3.ModItemExplorer.Plugin.RuntimeChecks` の静的メソッドを呼んだ。

## 回転の表し方

`RuntimeChecks.TransformExactness(100000, 1)` の結果。`Quaternion.Euler` に -360〜360 度の一様乱数を入れて作った四元数と、ランダムな 32 ビット列の float (NaN を除く) で数えた。

| 計測 | ビットが変わった数 / 100,000 |
|---|---|
| `localRotation` に入れて読み戻す | 39,967 (各成分の差は最大 3 ULP) |
| 読み戻した値をもう一度入れて読み戻す | 3,827 |
| `Quaternion.Euler(q.eulerAngles)` | 97,118 (q と -q の符号の反転を含む) |
| `XmlConvert.ToString` と `ToSingle` で float を往復 | 0 |

Unity は四元数を入れるたびに正規化し直し、その結果は入れ直しても止まらない。だから正は `PlacementState` の四元数にして Transform から読み戻さない。同じビットの四元数を入れれば Transform は同じビットになるので、復元した Transform は保存時の Transform とビット単位で比べられる。テストプロジェクト (.NET 9) でも、-0、非正規化数、`float.MaxValue` を含む `PlacementState` が XML を通ってビット単位で戻ることを確かめている。

## シーンを越えて残る GameObject

置き方の違う GameObject を作ってから、セーブの読込 (`GameSaveManager.LoadFromFile`) とタイトルへの戻り (`GameSessionManager.ReturnToTitle`) をして、残ったかを見た。

| 置き方 | セーブの読込 | タイトルへの戻り |
|---|---|---|
| シーンの GameObject | 消えた | 消えた |
| `DontDestroyOnLoad` | 残った | 残った |
| BepInEx の管理 GameObject の子 | 残った | 残った |
| `hideFlags = DontSave` | 残った | 残った |
| `DontDestroyOnLoad` と `DontSave` | 残った | 残った |

プラグインのルートは `DontDestroyOnLoad` にした。セーブの読込は `LoadSceneMode.Single` の `sceneLoaded` を起こし、配置の片付けが走った (下の「シーンの切り替え」)。

## 追加の位置

| カメラ | `cameraType` | `targetPosition` | `SpawnPoint.Default()` |
|---|---|---|---|
| 三人称の肩越し | `Target` | (65.607, 42.591, -19.290)。主人公の頭 (65.122, 42.595, -19.290) と同じ高さの 0.49 m 横 | 注視点そのもの |
| 一人称 (`CrcMove.FPSCamera.StartFPSMode`) | `Free` | (0, 0, 0)。`UltimateOrbitCamera` は無効 | 目の 1.5 m 先 (65.122, 42.671, -17.789) |

- 6F の自室の床にはコライダーが無い。主人公の足は y = 41.000 にあるが、そこから下へ `BackGround` 層を探しても何も当たらず、目の 1.5 m 先から範囲を区切らずに探すと 20.9 m 下の下の階の壁 (`WallCube (36)`、y = 21.832) に当たった。このため探す範囲を注視点の 2.5 m 下までにした。部屋では地面が見つからず、注視点そのものに置かれる。
- 地面の当たる場所では動いた。`WallCube (35)` (上面 y = 43.11) の上の (67.4, 43.5, -19.0) からは y = 43.109 を返し、床の上 (65.1, 42.6, -17.8) からは同じ点を返した。
- `Add` は見た目の底面の中心を指定の点に置く。チョーカーを置くと、根元は y = 41.228、見た目の底は指定どおり y = 42.591 で、1.36 m の差を埋めていた。30 度回した水飲み器も、見た目の底面の中心が指定の点と一致した。根元をそのまま置いていた版では、一人称でチョーカーが目の 1.4 m 上に出て見えなかった。

## 寿命

`RuntimeChecks.StartLifecycle(25)` を回した。1 周で次を行う。

1. 代表の 5 つ (`ck_水飲み器.menu`、`2206_bus_stop_i_.menu`、`accnip_awa2_i_.menu`、`SKB_maid_16_accKubiwa_i_.menu`、`kb-Hoshino_acchat_i_.menu`) を `Add` で置く
2. 5 つに乱数の位置、回転、軸ごとに違う拡縮を `SetPose` で入れ、1 つを非表示にする
3. 1 つ目を、置いた点にいちばん近いキャラ (主人公、0.48 m) の `Bip01 Head` にアタッチし、10 フレーム追従を見る。キャラの根元を 0.25 m 動かして 2 フレーム後に戻し、アタッチを外す
4. ここまでの 13 件を Undo で 1 件ずつ戻し、Redo で 1 件ずつ進め、各段で状態を控えと比べる
5. もう一度アタッチして、プリセットに保存し、全削除し、次のフレームで `Census()` を見る
6. プリセットを読み、XML を通した状態と復元した状態と Transform を保存時と比べる。読込を Undo して次のフレームで `Census()` を見て、Redo してもう一度比べる
7. 1 周目だけ、アタッチ先のキャラの guid を無いものに書き換えて読み、最後の姿勢で止まることを見てから Undo する
8. 全削除し、次のフレームで `Census()` を見る

| 項目 | 結果 |
|---|---|
| 失敗 | 0 件 (25 周) |
| 全削除と読込の Undo の次のフレームの `Census()` | 77 回ともすべて 0 (`MIE:` の Mesh、Material、Texture2D、GameObject と `texOwned`、`texBorrowed`) |
| XML を通した状態 | 全周で保存時とビット単位で一致 (ボーンの姿勢を含む) |
| 復元したワールドの配置の Transform | `localPosition`、`localRotation`、`localScale` が保存時とビット単位で一致 |
| 状態の四元数と `Wrapper.localRotation` の差 | 最大 2 ULP |
| アタッチと外しで保ったワールドの姿勢の差 | 4.3e-6 m、0 度 |
| 追従の誤差 (コルーチンで見た値) | 最大 7.63e-6 m |
| 追従の誤差 (`RenderPipelineManager.beginContextRendering` で見た値) | 最大 7.86e-6 m (375 回) |
| キャラの根元を 0.25 m 動かしたときのボーンの移動 | 0.2500〜0.2501 m |
| シーン全体の数 (始める前、frame 2516) | `material=4266 texture2D=3899 mesh=13502 gameObject=286243` |
| シーン全体の数 (終わった次のフレーム、frame 2969) | `material=4266 texture2D=3899 mesh=13502 gameObject=286243` |

- 追従の誤差は、x ≈ 65 m の float の刻み 2^-17 m = 7.63e-6 m と同じで、計算の丸めだけが残っている。描画の直前でも増えないので、`LateUpdate` のあとにボーンを動かす処理は無い。
- シーン全体の数は名前に頼らない突き合わせ。5 体を置いた状態では `material=4276 texture2D=3910 mesh=13507 gameObject=286272` で、増えた分 (Material +10、Texture2D +11、Mesh +5) は `Census()` の `material=10 texture2D=11 mesh=5` と一致した (GameObject の +29 は `MIE:` の 10 個とボーンの GameObject)。この確認ではゲームの側の数は動かず、4 種とも始める前の数に戻った。
- アタッチ先なしの確認では、配置が最後のボーンの姿勢から計算した場所 (誤差 1e-4 m 未満) に 2 フレーム止まり、Undo でアタッチ先が見つかる状態に戻った。
- 片付けの小さな手直しをした最後の DLL (SHA-256 `bf8f2c3b1fc0bf3ff21358b3f9a308ac57de4b90bdb52bff9960b1acfa22ab99`) を配備し直し、起動してセーブ 000 を読んだ直後に `StartLifecycle(5)` も回した。失敗は 0 件で、四元数の差は最大 2 ULP、保ったワールドの姿勢の差は 3.8e-6 m だった。シーン全体の数は Material、Texture2D、Mesh が始める前と同じで、GameObject だけが 1 つ増えた。増えたのはプラグインのルートで (子は 0)、この起動では最初の配置で作られ、全削除の後も残る。

## シーンの切り替え

`RuntimeChecks.PlaceSamples()` で 5 体を置き、1 体を主人公の頭にアタッチした (`mesh=5 material=10 texture2D=11 gameObject=10 texOwned=11`)。そのままセーブ 000 を読み込んだ。

| 時点 | 結果 |
|---|---|
| 読込中 (frame 4567) | 配置 0、`CanUndo=False`、`Census()` はすべて 0 |
| 読込の後 (frame 4996) | `Census()` はすべて 0。プラグインのルートは 1 つ残っている |

読込の後のシーン全体の数は `material=4260 texture2D=3899 mesh=13487 gameObject=286228` で、配置の前とは違う。前のセッションで配置をせずに同じセーブを読み直したときも同じ数だったので、読み直した後のゲームの状態の数で、配置の残りではない。

## 外からの破棄

3 体を置いて 1 体の `Wrapper` を `Object.Destroy` したら、次のフレームで配置は 2 体になり、`Census()` は `mesh=3 material=8 texture2D=9` から `mesh=2 material=3 texture2D=7` へ減った (水飲み器の Material 5 枚とテクスチャ 2 枚)。続けてプラグインのルートを破棄したら、配置は 0 体で `Census()` はすべて 0 になった。次の `Add` でルートは作り直された。

## ログ

確認の間の BepInEx のログに、プラグインのエラーと例外は無かった。警告は外からの破棄の確認で出た 3 行 (`配置 N の GameObject が外から破棄されたので片付けました`) だけだった。

## 気づいたこと

- 6F の自室のように床にコライダーの無い場所では、三人称の追加の位置は主人公の頭の高さになる。床の高さを主人公の足 (`PlayerMoveController` の位置) から取る手はあるが、画角 35 度のカメラから 2 m 先の床は画面の下に外れて見えないので、注視点に置くほうが見つけやすい。
- 背の高いモデル (水飲み器、1.05 m) は見た目の底を目の高さに置くので、上が画面から切れる。
- 外から破棄された配置は履歴に残ったままで、その配置の追加を Undo しても何も起きない (実機で 3 回空振りした)。
