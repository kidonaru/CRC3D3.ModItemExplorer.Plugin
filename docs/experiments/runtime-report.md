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

# ウィンドウとギズモの確認 (UI)

2026-12-10 に、ウィンドウ (`ExplorerWindow`)、ギズモ (`GizmoDriver`)、選択の点滅 (`SelectionHighlight`)、キー入力の遮断 (`GameHotkeyGuard`) を配備した CRC 3D 3 で、設計書の「検証」の 2 と 4 を確かめた。

- DLL: SHA-256 `6e7ed603c1d44a1409edce3e1b9c6175e2012e476f6e48bd3d85ce73c82b9e5f` (ビルドと配備先で一致、コミット `ff1d08d`)。画面は 1 つ前の DLL (`fee4de01…`、違いは `StartUiCycle` の準備だけ) で撮った
- セーブ 000 (2026-12-08 22:57) を読み込み、`SceneWorld` の 6F の自室で確かめた。カメラは三人称の肩越しで、前を向いたまま動かしていない。セーブはしていない。
- マウスとキーは実機に送れないので、入力の経路はプラグインの型を `eval_csharp` から呼んで通した。ギズモは `GizmoDriver.TryGrab`、`DragTo`、`EndDrag` を、実際のマウスと同じく画面の座標で呼んだ。数値の入力は `ExplorerWindow.EditPose` を、打ち込みと同じ `EditGesture.Typing` とキーボードのフォーカスの ID で呼んだ。

## 画面

| アイテム | 配置 |
|---|---|
| ![アイテムのタブ](img/ui-items.png) | ![配置のタブ](img/ui-placements.png) |
| プリセット | 設定 |
| ![プリセットのタブ](img/ui-presets.png) | ![設定のタブ](img/ui-settings.png) |

アイテムのタブは「table」で検索した 31 件で、見えている 11 行にだけアイコンを読んでいる。配置のタブは水飲み器を選んだところで、選択中の行と移動のボタンが緑になっている。ウィンドウの背景には、緑に光った水飲み器と移動のギズモが透けて見える。

![移動のギズモと選択の点滅](img/ui-gizmo-move-highlight.png)

`camera:CameraMain` で撮った。どちらの配置にもギズモが出ていて (設定の既定 `すべて`)、選んだ水飲み器が緑に光っている。ギズモは水飲み器の台に隠れず、手前に描かれている。

![回転のギズモ](img/ui-gizmo-rotate.png)

選択をテーブルに移して回転のギズモにした。水飲み器の `_Color` は 5 枚とも `(1, 1, 1, 1)` (float のビットで `3F800000`) に戻った。

## ウィンドウを通した操作と後片付け

`RuntimeChecks.StartUiCycle(20, 10)` を回した。手順は次のとおり。

1. 準備: 見える配置と隠した配置を置いてウィンドウの 4 つのタブを 1 度ずつ描き、片付けてウィンドウを閉じる。一度だけ作られるもの (下の「準備で作られるもの」) をここで作る
2. ウィンドウを閉じた状態で、シーン全体の数を控える
3. ウィンドウを開いて配置のタブを出したまま、`StartLifecycle(20)` を回す
4. UI の手順を 10 周回す。1 周で、検索欄に代表の `.menu` の名前を入れて一覧から `RequestAdd` で置き、光ったことを見て、ギズモを掴んで動かし、Undo と Redo をして、数値の欄に 3 回打ち込み、Undo と Redo をして、選択を外して色を見て、プリセットに保存し、全削除し、プリセットを読み、全削除する
5. ウィンドウを閉じ、次のフレームで `Census()` とシーン全体の数を見る

色の正は、同じ `.menu` を `ModelLoader.LoadFromMenu` で別に読んだときの `_Color` で、選択を外した直後のマテリアルの色とビット単位で比べた。

| 項目 | 結果 |
|---|---|
| `StartLifecycle(20)` (ウィンドウを開いたまま) | 失敗 0 件。四元数の差は最大 2 ULP、保ったワールドの姿勢の差は 3.8e-6 m、描画の直前の追従の誤差は最大 1.9e-6 m (300 回) |
| UI の手順の失敗 | 0 件 (10 周) |
| 一覧から置いた時間 (代表 5 種、10 回) | 最大 36 ms、平均 23 ms |
| 読み込み中の表示を描いたフレームから読み込みを始めたフレームまで | 10 回とも 1 フレーム |
| 光らせたマテリアル / 色が元と変わったのを見たマテリアル | 18 / 18 |
| 選択を外したあとの `_Color` | 10 回とも、別に読んだものとビット単位で一致 |
| ギズモのドラッグ、3 回の打ち込み | どちらも Undo 1 回で操作の前の状態にビット単位で戻り、Redo で後の状態に戻った |
| プリセットを通した状態と Transform | 保存時とビット単位で一致 |
| ウィンドウを閉じた次のフレームの `Census()` | `MIE:` の Mesh、Material、Texture2D、GameObject、`texOwned`、`texBorrowed`、`MIE-icon:` の Texture2D、`IconCache` の数がすべて 0。`errorShaderRenderers=0` |
| シーン全体の数 (準備の後、ウィンドウを閉じた状態) | `material=4269 texture2D=3918 mesh=13502 gameObject=286243` (frame 1159) |
| シーン全体の数 (ウィンドウを閉じた次のフレーム) | `material=4269 texture2D=3918 mesh=13502 gameObject=286243` (frame 1662) |
| 起動直後からの Texture2D と Material のインスタンス ID の差 | 増えたのは下の「準備で作られるもの」だけで、減ったものは 0 |

### 準備で作られるもの

起動直後 (セーブを読んだ直後) と、`StartUiCycle` の後でインスタンス ID を突き合わせると、増えたのは次のものだけで、減ったものは無かった。どれも 1 つのプロセスで 1 度だけ作られ、2 回目の実行では増えない。

- Texture2D: IMGUI の `UnityGUIClip`、`GUIView.InitStyles` の 1x1 の色のテクスチャ 9 枚、組み込みのスキンのテクスチャ (`box`、`button`、`toggle`、`toggle on`、`textfield`、`vertical scrollbar`、`vertical scrollbar thumb`)
- Material: IMGUI の `Hidden/Internal-GUITextureClip`、`Hidden/Internal-GUITextureClipText`、ギズモの線の `Hidden/Internal-Colored`
- GameObject: プラグインのルート `CRC3D3.ModItemExplorer.Plugin` (GameObject は 1 つ前の DLL の実行で突き合わせた)

組み込みのスキンのテクスチャは、その状態のコントロールを初めて描いたときに読まれる。準備で隠した配置を描くまでは、寿命の確認の中で初めて非表示のトグルを描いたときに `toggle` が読まれ、シーン全体の Texture2D が 1 つ戻らなかった (同じプロセスで 2 回目を回すと、インスタンス ID で増減 0)。

## キー入力の遮断

- 入力欄に打っている状態を作り (`WindowManager` の `_focusInWindow` と `GUIUtility.keyboardControl` を書いた)、パッチの前処理を呼んだ。`W` はゲームの元のメソッドを呼ばずに false を返し、`Mouse0` は元のメソッドを呼んだ。状態を戻すと `W` も元のメソッドを呼んだ。
- `InputUtility` の前処理は、移動のモード (`PlayerInput.Mode.Move`) の間に 1 フレームあたり約 27 回呼ばれた (184 フレームで 4,968 回)。CRC の移動の入力 (`PlayerInput` の WASD と Shift) は毎フレーム `InputUtility.GetKey` を呼ぶので、呼び出し元に埋め込まれずにパッチが効いていると見ている (どのキーの呼び出しかは数えていない)。
- 開閉キーの遮断は MToonMaid と同じ判断 (`HotkeyInputRule`) をそのまま使っている。キーを押せないので、実機では確かめていない。

## ログ

確認の間の BepInEx のログ (`LogOutput.log`) と Unity のログ (`Player.log`) に、プラグインのエラー、警告、例外は無かった。`Hidden/InternalErrorShader` はどちらのログにも出ず、`Census()` の `errorShaderRenderers` は 0 だった。

`StartUiCycle` のコルーチンで出た例外は `LogOutput.log` に出ず、`%USERPROFILE%\AppData\LocalLow\KISS\CRC 3D 3\Player.log` にだけ出た (作りかけの版の確認で 1 度出た)。実機で確かめるときは両方を見る。

## 気づいたこと

- ギズモの軸の線のちょうど上 (画面の同じ列) を押すと掴めないことがある。追加した直後の配置はカメラの注視点にあり、カメラがワールドの軸を向いていると、視線を含む面ハンドルが画面で線に潰れる。`TransformGizmo.IsInsideTriangle` は潰れた三角形の延長線上の点を内側とみなし、面を掴もうとして交点が取れずに諦める。軸から 2 ピクセル離すと掴めた (`DragGizmo(962, 613.7)` は掴み、`DragGizmo(960, 613.7)` は掴まなかった)。MTEUtils の判定なので、このリポジトリでは直していない。
- 光らせる色の往復は `Time.time` で決まるので、撮る瞬間によっては元の色に近い。同じ状態で 3 回撮って 1 回目と 2 回目は白に近く、3 回目は緑だった。
- 代表 5 種は軽いので一覧から置く時間は 50 ms 未満だった。重い Mod (`CM3D2\etc\フィッシュル(原神)\ワンピース\yukukanezamadefeixieer_onep_z1_i_.menu`) を `RequestAdd` で置くと、「読み込み中です」を描いたのがフレーム 3691、読み込みを始めたのがフレーム 3692 で、読み込みに 1,755 ms かかった。

# 最終確認 (受け入れ条件 3 つ)

2026-12-10 に、コメントの見直しと名前の直しを終えた最終の DLL で、受け入れ条件の 3 つを通しで確かめた。

- DLL: SHA-256 `a874a53f2308…` (コミット `71f1c25` のビルドを配備)。ゲームを終了して配備し、起動し直してセーブ 000 を読み込んだ。セーブはしていない。
- Mod フォルダー: `D:\CRC 3D 3\Mod` (空) と `W:\COM3D2_5\Mod`。索引 166,764 ファイル、一覧 31,176 件。

## 1. バイナリ完全性

- `CorpusTests` (`MIE_CORPUS=W:\COM3D2_5\Mod`、最終のコード): 153,863 ファイルを解析し、未処理の例外は 0 件。失敗は `.tex` 18、`.mate` 2、`.model` 2、`.menu` 0、`.pmat` 0 で、`corpus-report.md` と同じ。全形式の解析は 2 回とも約 2 分 (120,518 ms と 117,438 ms) で、`corpus-report.md` の 16.7 s より 7 倍遅かった。索引の構築 (810 ms) と一覧の作成 (2,198 ms) は前回と同じ程度。続けて回しても速くならなかったので OS のキャッシュでは説明できず、原因は確かめていない。
- `RuntimeChecks.StartValidateModels` (全 `.model`、1 フレームに 250 ms ずつ): 10,093 件のうち 10,091 件を組み立てて Mesh も正しかった。解析の失敗は `corpus-report.md` と同じ 2 件で、組み立ての失敗、未処理の例外、Mesh の不正は 0 件。600 秒かかった。終わったあとの `Census()` はすべて 0。中身が ZIP の `face_IL20201207.model` の理由は「ヘッダーが CM3D2_MESH ではありません: 別の形式のファイル」になり、読めないバイト列は出なくなった。

## 2. 描画健全性

代表 9 種 (不透明 2、アウトライン 2、半透明 3、カットアウト 1、Unlit 1。31 m のジオラマ背景は部屋に入らないので外した) を部屋に並べ、ウィンドウを開いて 1 体を選んだ。`Census()` は `mesh=9 material=17 texture2D=21 errorShaderRenderers=0`。画面にマゼンタは無い。

![代表 9 種とウィンドウとギズモ](img/final-representatives.png)

## 3. 寿命と状態の整合

ウィンドウを開いたまま `RuntimeChecks.StartUiCycle(20, 10)` を回した (起動し直した直後)。

| 項目 | 結果 |
|---|---|
| `StartLifecycle` 20 周 (追加、Transform の変更、アタッチ、Undo と Redo、プリセットの保存、全削除、プリセットの読込、比較) | 失敗 0 |
| UI の手順 10 周 (一覧から追加、点滅、ギズモのドラッグ、Undo と Redo、3 回の打ち込み、選択を外した色の比較、プリセットの保存と読込、全削除) | 失敗 0 |
| 状態と Transform の四元数の差 | 最大 2 ULP |
| アタッチの付け外しで保ったワールド姿勢の差 | 1.91e-6 m、0 度 |
| 追従の誤差 (描画直前、300 回) | 7.63e-6 m |
| 一覧からの追加 | 最大 43 ms、平均 24 ms。読み込み中の表示はいつも読み込みの 1 フレーム前 |
| 点滅 | 18 個のマテリアルを光らせ、18 個とも色が変わった。外したあとの `_Color` は別に読み込んだ同じモデルとビット単位で同じ |
| ウィンドウを閉じた次のフレームの `Census()` | `MIE:` の 4 種、`texOwned`、`texBorrowed`、`MIE-icon:`、`iconLive` がすべて 0 |
| シーン全体の数 | 前後とも `material=4263 texture2D=3918 mesh=13502 gameObject=286243` |

その前に代表 9 種を置いて片付けたときも、次のフレームの `Census()` は 0 だった。このときシーン全体の Material は 3、Texture2D は 16 増えていた。間にウィンドウを初めて開いたので、「準備で作られるもの」(IMGUI のスタイルとギズモのマテリアル) と見ている (インスタンス ID では確かめていない)。2 回目以降に開いても増えないことは、上の `StartUiCycle` の前後の数が同じことで確かめた。

## ログ

`LogOutput.log` と `Player.log` に、エラーと例外は 0 行。描画と寿命の確認の間は、プラグインの警告も 0 行だった。全 `.model` の確認では警告が 1,075 行出た。内訳は先頭の「実機での組み立てと描画の確認」と同じで、Mod にも CRC にも無いテクスチャの名前 1,071 (名前ごとに 1 回)、版 2000 の `.tex` の解析の失敗 2、CRC に無いシェーダーの代用 2 (`ニャル子_mesh`、`mantex_poko`)。

# 移植版の実機確認 (手順 d)

2026-12-10 に、`docs/port-plan.md` の 6 節 d と受け入れ条件の 3 つを、移植版 (移植元 v2.6.0.0 を写して CRC 用に書き換えたもの) で確かめた。

- DLL: Release ビルド。確認の大半は SHA-256 `9d4e95b6…` (コミット `b4d5995` と同じ中身)、幅の修正の確認は `323473f9…` (コミット `74b7d2b`)。どちらもビルドと配備先で一致。ゲームを止めて配備し、起動してセーブ 000 (2026-12-08 22:57) を読んだ。セーブはしていない。
- Mod フォルダー: `D:\CRC 3D 3\Mod` (空) と、設定の追加フォルダー `W:\COM3D2_5\Mod`。
- 入力: キーとマウスは `proto/send-input.ps1` で OS の入力として送った (ゲームのウィンドウを前に出し、`keybd_event` と `mouse_event` を使う)。ギズモのドラッグ、タイルのダブルクリック、数値の打ち込み、Ctrl+Z などは、この実際の入力で確かめた。状態は devbridge の `eval_csharp` で読んだ。
- 比べる相手: COM3D2.5 に入っている移植元 v2.6.0.0 (`Sybaris\UnityInjector`) を起動して撮った。撮る前に移植元の設定ファイルを控え、終わってから戻した (メニューのキャッシュは起動時に書き直された)。

## d の各項目

| 項目 | 結果 | 確かめ方と数字 |
|---|---|---|
| 1. 読み込みとログ | 通過 | `LogOutput.log` に `Loading [CRC3D3.ModItemExplorer.Plugin 0.1.0]` と「初期化中」。確認の全体 (1,637 行) でエラーと例外は 0 行。`Player.log` にも例外と `Hidden/InternalErrorShader` は 0 行。プラグインの警告は、重複の出力 (頼んだもの) と、寿命のループがわざと外から破棄した 30 回の片付けだけ |
| 2. 開閉と入力 | 通過 | Alt+I で `isEnable` が true と false に切り替わった。CRC の `InputManager` に I の操作は無く (E、Esc、M、Q、R、P、T)、ゲームのコードに `KeyCode.I` も無い。W を 0.6 秒押すと主人公が 1.09 m 進み、検索欄を押してから 0.8 秒押すと 0 m で、検索欄に w が入った。W を押して歩いている最中に [設定] を押すと、4.27 m 進みながら設定に切り替わった |
| 3. 一覧 | 通過 | 下の「一覧の件数」。開いてから一覧ができるまで 2.3 秒以内 (キャッシュあり、ウィンドウを開いた t=70.3 s の次の確認 t=72.6 s で済んでいた)。キャッシュを消して作り直すと約 7 秒 (OS のファイルキャッシュは温まっている)。検索 (「table」で 32 件、「2206_bus_stop」で 2 件)、タグ (トップスで 9 件)、フラットビュー、並べ替え (名前の降順でナビとタイルが逆順)、お気に入り (☆で追加と解除)、履歴 (置いたアイテムが載る) が動いた |
| 4. 置く | 通過 | タイルのダブルクリックで `SpawnPoint.Default()` と同じ (65.791, 42.591, -16.525) に置かれた。バリエーションのウィンドウのダブルクリックで `2206_bus_stop_z1_i_.menu` が、[配置] で選んだバリエーションが置かれた。置いたものは配置中とモデル操作ウィンドウの一覧に出た |
| 5. 描画 | 通過 | 下の「描画健全性」 |
| 6. ギズモ | 通過 | 画面に写る。移動の軸を実際のドラッグで掴むと x が +0.117 m 動いた (軸の線の 3 px 下を掴んだ。線の真上は試作のときと同じく掴めない)。Z、X、C で移動、回転、拡縮に切り替わり、Ctrl+Z で Z は効かなかった。表示対象の「選択中」で選んだモデルにだけギズモが出た。ホイールはウィンドウの外ではカメラが 0.3 m 寄り、メインとモデル操作のウィンドウの上では 0 m |
| 7. 操作 | 通過 | 数値の打ち込み (位置 X に 64)、XYZ連動 (拡縮 0.5 が 3 軸に入る)、親メイド (主人公の頭。歩かせても頭との差は 0 m)、親モデル (ワールドの位置を保って子になる)、レイヤー (Charactor で層 6、Undo と Redo で戻る)、表示の切り替え、一覧の x での削除、[リセット] の確認から全削除が動いた。アタッチした小物の `lossyScale` は下の「アタッチの歪み」 |
| 8. プリセット | 通過 | 名前を打って [保存] で `ModelPresets\porttest.xml` ができた。XML は `version` 4 で、各項目に `fileName` と `filePath` (フルパス) と姿勢がある。全削除して [読込] を押すと、8 体の状態の文字列と Transform (`localPosition`、`localRotation`、`localScale` を `R` 書式で) が保存時と一致した。[削除] でファイルが消えた |
| 9. Undo と Redo | 通過 (直した) | 下の「Undo と Redo」 |
| 10. モデル再読込 | 通過 | 水飲み器の `.menu`、`.model`、`.tex` 3 つを `D:\CRC 3D 3\Mod\__mie_reload_test\` に写して置き、写した `ck_水飲み器.tex` の赤を強めて書き直してから [モデル再読込] を押すと、写した方だけが赤くなり、`W:` の方は変わらなかった (`img/port-06-reload-tex.png`)。テクスチャの InstanceID も写した方だけ変わった。確認の後に写したフォルダーは消した |
| 11. 片付け | 通過 | 下の「寿命」 |
| 12. 設定 | 通過 | 追加フォルダーの [削除] で索引が 5 ファイル (一覧 1 件) になり、`W:\COM3D2_5\Mod` を打って [追加] で 166,764 ファイル、11,521 件に戻った。[アイテム更新] で写したフォルダーの `.menu` が載り (38,190 件、11,522 件)、消した後の更新で元に戻った。[キャッシュを再構築] は確認のダイアログの後に約 7 秒で作り直した。重複の [出力] は 475 件で、索引から数えた重複 (`.menu` 369、`.mod` 0、`.model` 106) と同じ |

### 一覧の件数

一覧の葉 (`MenuItem`) は 11,521 件で、葉が持つ `.menu` (バリエーションを含む) は 25,637 件、ファイルとして重なりは無い。別に `ModMenuLoader.LoadDirect` で索引の `.menu` 38,189 件を読んで分けると、表示するもの 25,637 件 (元 11,433、バリエーション 14,204)、隠すもの 8,790、男性 16、`additem` 無し 3,746 で、表示する 25,637 件のパスの集合は一覧の集合と過不足なく一致した。葉の数 11,521 と元の 11,433 件の差 88 は、元が一覧に無く先頭のバリエーションを元にした組と見ている (`CollectVariationMenu` の作りからの推論で、組を数えてはいない)。

## 受け入れ条件

### 1. バイナリ完全性

`CorpusTests` (`MIE_CORPUS=W:\COM3D2_5\Mod`) を今のコードで回した。153,863 ファイルを解析して未処理の例外は 0 件。失敗は `.tex` 18、`.mate` 2、`.model` 2、`.menu` 0、`.pmat` 0 で、失敗したファイルの一覧と終端の残りの分類 (None、StaleOverwrite、Unknown の件数) は `corpus-report.md` と同じ。違いは ZIP の `face_IL20201207.model` の理由の文言だけ (前の「最終確認」で直したもの)。全形式の解析は 131,622 ms (前回 117〜126 s)、索引は 1,803 ms。

### 2. 描画健全性

代表 9 種 (不透明 2、アウトライン 2、半透明 3、カットアウト 1、Unlit 1) を、プラグインの配置の道 (`SelfModelPlacer.CreateModel`) で置いた。マテリアルのシェーダーと描画順は「実機での組み立てと描画の確認」の表と同じで、`Census()` は `mesh=9 material=17 texture2D=21 errorShaderRenderers=0` (前回と同じ数)。

![代表 9 種のうち小物 (近く)](img/port-03-representatives-near.png)

左から水飲み器、花のテーブル飾り、髪飾りの輪 (アウトライン)、泡 (半透明)、水鉄砲 (半透明)、チョーカー (カットアウト)、ヘイロー (Unlit)。奥はバス停 (アウトライン) の柱と標識。

![バス停とバスケットゴール (遠く)](img/port-04-representatives-far.png)

バスケットゴールの板が半透明で、奥の窓が透けて見える。網も出ている。

### 3. 寿命と状態の整合

- `RuntimeChecks.StartLifecycle(20)` をウィンドウを開いたまま回し、失敗 0 件。続けて別のセーブの読み直しの後に `StartLifecycle(10)` も失敗 0 件。各周で、置く、Undo と Redo、削除の Undo と Redo、作り直した配置の後の履歴 (下)、乱数の姿勢、非表示、頭へのアタッチ、13 段の Undo と Redo、プリセットの保存と全削除と読込、外からの破棄、モデル再読込、全削除を通す。
- 全削除と読込の後の次のフレームの `Census()` は毎回 `MIE:` の Mesh、Material、Texture2D、GameObject と `texOwned`、`texBorrowed` が 0。
- 始める前と終わった後の Mesh、Material、Texture2D を InstanceID で突き合わせた (22,186 個)。`StartLifecycle(10)` と、代表 9 種の配置、プリセットの保存と読込、全削除の後で、増えたのは `MIE-icon:` の Texture2D 4 枚だけ、消えたものは 0。シーン全体の数は Material 4,749、Mesh 13,487、GameObject 286,228 が前後で同じで、Texture2D は 3,950 から 3,954 (アイコン 4 枚)。
- 増えた 4 枚は、モデル操作ウィンドウの一覧に描いた置いたモデルのアイコン (`ck_水飲み器_i_.tex`、`accnip_awa2_I_.tex`、`SKB_maid_16_accKubiwa_i_.tex`、`kb-Hoshino_i_.tex`)。移植元と同じく `TextureManager` が持ち、シーンが切り替わったときにプラグインが無効なら捨てる。有効のままセーブを読み直すとアイコンは 89 枚のまま残り、Alt+I で閉じてから読み直すと 0 枚になった。置いたものの `MIE:` は、どちらの読み直しでも 0。

### Undo と Redo

- 計画の 8 節の 11 のとおり、Undo で消して Redo で作り直した配置を、その後の項目が指せずに捨てていた。手順 c のコードでは「置く、動かす、Undo、Undo、Redo、Redo」で動かした位置に戻らない (単体テストで、表を外すと落ちることを確かめた)。コミット `b4d5995` で、作り直す前のラッパーから今のラッパーを引く表を履歴に持たせて直した。
- 実際のキーで確かめた: ギズモのドラッグを Ctrl+Z 1 回で戻し、Ctrl+Y 1 回で進めた。表示の切り替えと一覧の x での削除を、Ctrl+Z 1 回ずつで戻した (削除は作り直し)。
- そこから履歴を 15 件すべて Undo (3 体とも消える) して 17 件 Redo すると、各段の状態の文字列が Undo のときに控えたものと一致し、最後は削除の後の状態に戻った。作り直した 3 体に、移動、数値の打ち込み、頭へのアタッチ、モデルへのアタッチ、表示、削除がすべて当たった。
- `RuntimeChecks` の recreate の段 (置いて動かし、Undo 2 回と Redo 2 回で動かした後に戻る。置いて消し、削除の Undo と配置の Undo で何も残らない) は 30 周とも通った。

### アタッチの歪み

この場面のキャラの頭のボーンの `lossyScale` は、主人公 (0.992, 0.996, 1.000)、関谷渚沙 (0.988, 0.994, 1.000)、いちばん歪む内海苺 (0.964, 0.982, 1.000)、受付の 2 人 (0.932, 0.937, 0.940、軸の差は 0.8%)。内海苺の頭に付けたヘイロー (下) と、同じ向きで付けないヘイロー (上) を並べて輪に正対して撮り、輪の幅はどちらも 167 px だった。見て分かる歪みは無いので、移植元のボーンの子にする作りのままにする。

![付けないヘイロー (上) と、いちばん歪む頭に付けたヘイロー (下)](img/port-05-attach-skew.png)

## キーの重なり

ギズモと Undo の既定のキーのうち、CRC の `SceneWorld` で使われているのは C だけだった。`NavigationWindowManager` (道案内の終了)、`MessengerManager` と `ARMessageWindowManager` (「いいえ」) が `UnityEngine.Input.GetKeyDown(KeyCode.C)` を直接読む。X はスクリーンショットで Shift か Alt と組み合わせたときだけ、Z と Y は `SeahorseScript` だけ、Ctrl は ADV のスキップと、無効になっている (`SpinEnabled` が false) カメラの回転だけ。C は `GameHotkeyGuard` がパッチする `InputManager` と `InputUtility` を通らないので、規則 (`HotkeyInputRule`) を広げても止められない。道案内の間にモデルのモードで C を押すか、検索欄に c を打つと道案内が終わる。手を入れず、計画の 8 節の 12 に書いた (推論: 道案内中に試してはいない。コードを読んで判断した)。

## 移植元との見た目の違い

移植元は COM3D2.5 の v2.6.0.0 を同じ大きさのウィンドウで撮った。`img/img_01`〜`06` は v1.0.0〜v1.6.0.0 の画像なので、今のコードとの違いは「版の違い」とした。

| 移植版 | 移植元 v2.6.0.0 |
|---|---|
| ![](img/port-07-main-flat-view.png) | ![](img/port-10-source-main-flat-view.png) |
| ![](img/port-13-model-operation.png) | ![](img/port-11-source-model-operation.png) |
| ![](img/port-09-settings.png) | ![](img/port-12-source-settings.png) |

| 違い | 分類 |
|---|---|
| タイトルの版 (0.1.0 と 2.6.0.0) | 計画した変更 (別のプラグイン) |
| 編集モードに [メイド] が無い。img_01 の 2 行目 (メイド、マスク、プリセット、一時記録) が無い | 計画した省略 (着せ替え) |
| 2 行目の「配置プラグイン [<][ModItemExplorer][>]」が無い | 計画した省略 (2.3 節) |
| フラットビューに `.anm` の「アニメ」のタイルが無い | 計画した省略 (モーションはメイド側) |
| パンくずが `Root \ Mod \ Mod \ ぐるぐるクマ` | 計画した変更 (7 節の 2。追加のフォルダーの名前が Mod) |
| 文字とタイルが移植元より 1 割小さい | 計画した省略。移植元は SceneEditor と共通の UI 倍率 (`UIScaleClient`、この環境では 110%) を使い、移植版は設定の倍率 (100%) だけを使う |
| 設定に「SceneEditor の UI 倍率と共通です」、「公式アイテムをMPN毎に表示する」、カスタムパーツの 2 行が無く、「追加の Mod フォルダー」の行がある | 計画した省略と変更 (7 節の 1、2.3 節) |
| モデル操作のタブの行に [元に戻す][やり直す] があり、最小幅が 510 | 計画した変更 (7 節の 3)。480 では [モデル再読込] と [元に戻す] が重なっていた (移植の不具合)。`74b7d2b` で、移植元の [リセット] の前と同じ余白が残る 510 にした |
| [R] などの欧文の字形が違う | 環境の違い (CRC の IMGUI の既定のフォント) |
| img_01 ではウィンドウが不透明に見える | 違いなし。どちらも `box` の半透明の背景で、img_01 は後ろが暗い |
| img_01 の「表示」がボタンの並び | 版の違い。v2.6.0.0 はドロップダウンで、移植版も同じ |
| モデル操作ウィンドウでレイヤーの行が見えない | 移植元の不具合をそのまま写した。移植元 v2.6.0.0 でも見えない。手順 e で直した (計画の 7 節の 6) |
| img_03〜06 (カラーパレット、カスタムパーツ、髪の長さ、モーション) | 計画した省略 |
| ギズモの Local と Global、ハイライトの入り切り | 違いなし (設定とボタンの状態) |

![移植版の 2 つのウィンドウと置いたモデル](img/port-08-windows.png)

# 仕上げの確認 (手順 e)

2026-12-10 に、`docs/port-plan.md` の 6 節 e の後のコード (コミット `0e713b3`) で確かめた。

- ビルドは警告 0、エラー 0。単体テストは 127 件が通り、1 件はスキップ (コーパステスト。`MIE_CORPUS` が無いとき)。
- Release の DLL (SHA-256 `a78632b4…`) をゲームを止めて配備し、ビルドと配備先で一致した。起動してセーブ 000 (2026-12-08 22:57) を読んだ。セーブはしていない。
- `RuntimeChecks.StartLifecycle(5)` を 2 回回して、どちらも失敗 0 件。1 回目の前後で Material が 1、Texture2D が 5 増えた。Texture2D のうち 4 枚は一覧のアイコン (`MIE-icon:`) で、残りの Material 1 と Texture2D 1 は名前が `MIE` で始まらず、2 回目の前後では増えなかったので、初めて描いたときに 1 度だけ作られるものと見ている (推論。名前は調べていない)。2 回目の前後は Material 4,269、Texture2D 3,937、Mesh 13,502 で同じ。
- 代表 9 種を `RuntimeChecks.Place` で置き、シェーダーと描画順は「移植版の実機確認 (手順 d)」と同じ、`Census()` は `mesh=9 material=17 texture2D=21 errorShaderRenderers=0` で d と同じ。全削除の次のフレームで `MIE:` の数はすべて 0。
- `LogOutput.log` にエラーと例外は 0 行。警告は寿命のループがわざと外から破棄した 10 回の片付けだけ。`Player.log` に例外と `Hidden/InternalErrorShader` は 0 行。
- レイヤーの行は、高さ 519 と最小の 354 のどちらでも見えた (`img/port-14-model-operation-layer-row.png`、`img/port-15-model-operation-min-height.png`)。

| メインウィンドウ | モデル操作ウィンドウ (9 体を置いた状態) |
|---|---|
| ![](img/port-16-final-main-window.png) | ![](img/port-17-final-model-operation.png) |

# Undo と Redo を外した後の確認

2026-12-10 に、配置の Undo と Redo を外したコミット `212b1d1` を確かめた (計画の 7 節の 3)。上の手順 d の「Undo と Redo」と、寿命のループの Undo と Redo の段は、外す前の記録。

- ビルドは警告 0、エラー 0。単体テストは 118 件が通り、1 件はスキップ (コーパステスト)。積み場と `ReplacementTable` のテスト 9 件を消した。
- Release の DLL (SHA-256 `a72838a2…`) をゲームを止めて配備し、ビルドと配備先で一致した。この DLL は `212b1d1` からコメントを 1 行消す前のビルドで、`212b1d1` のビルドと `ilspycmd` の逆コンパイルの結果が同じ。起動してセーブ 000 (2026-12-08 22:57) を読んだ。セーブはしていない。
- 設定ファイルには `Undo` と `Redo` のキーが残っていた。新しい DLL はエラー無く読み、保存し直したファイルとの差は、その 2 つの `<keyBind>` が消えただけだった。お気に入り、追加の Mod フォルダー、ウィンドウの幅 510 は残った。外す前の DLL では、知らない名前の `<key>` を `XmlSerializer` で読むと `Instance validation error: 'Bogus' is not a valid value for KeyBindType.` の例外が出た。
- モデル操作ウィンドウを移植元と同じ幅 380 にして撮った。タブの行は [操作][プリセット][モデル再読込][リセット] だけで、[モデル再読込] の右端と [リセット] の左端の間は 25 px (画素の列で測った)。レイヤーの行も見える。
- `RuntimeChecks.StartLifecycle(5)` を 2 回回して、どちらも失敗 0 件。各周で、置く、削除、乱数の姿勢、非表示、頭へのアタッチ、プリセットの保存と全削除と読込、外からの破棄、モデル再読込、全削除を通す。全削除の後の `Census()` は `MIE:` の Mesh、Material、Texture2D、GameObject と `texOwned`、`texBorrowed` がすべて 0。シーン全体の数は、2 回目の前後で Material 4,263、Texture2D 3,937、Mesh 13,502 で同じ。1 回目の前後では Texture2D が 3,935 から 3,937 に増えた。配置のテクスチャ (`MIE:`) は 0 なので、アイコン (`MIE-icon:`) の分と見ている (推論。アイコンは 1 回目の前に 2 枚、後に 5 枚で、ループが始まる瞬間の数は測っていない)。
- `LogOutput.log` にエラーと例外は 0 行。警告は寿命のループがわざと外から破棄した 10 回の片付けだけ。`Player.log` に例外と `Hidden/InternalErrorShader` は 0 行。

![Undo と Redo を外したモデル操作ウィンドウ (幅 380)](img/port-18-no-undo.png)
