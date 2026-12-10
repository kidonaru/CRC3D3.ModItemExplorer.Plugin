# 公式のゲーム内オブジェクトで配置できるもの（2026-12-10 調査）

公式のゲーム内オブジェクトを ModItemExplorer から置けるようにする前段の調査。実機（SceneWorld、セーブ読込済み）で `eval_csharp` を使って確かめた。

## 結論

- 置けるのは Bg カタログ（`catalogType = Bg`、`bg` と `bg_2`）の prefab 448 件。全件を `GameMain` の `BgManager.AddBgItem(key, name)` で生成して消し、448 件とも成功した。
- 内訳は小道具（名前に `odogu` を含む）266 件と、ステージや建物 182 件。
- 小道具は 1 件あたり最大 52ms、266 件の合計 0.3 秒。描画は追加の手当て無しで正しく出る（`MyURP/MyURPShader`、ブーケで目視確認）。
- 日本語の表示名はガチャ・クレーン・景品交換の 42 件だけにある（`CRC.Database.GachaponPrizesData` の `displayName` と `assetName`）。残りはアセット名しか無い。

## カタログの一覧

`GameResource.AssetManager.locationMap.catalogs` に `AssetBundleCatalog` が 24 個ある。`Addressables.ResourceLocators` はキーが 0 件で使えない。

| catalogType | カタログ | 件数 | 中身 |
|---|---|---|---|
| Bg | `bg`、`bg_2` | 446 + 14 (重複を除き 448) | 拡張子なしの prefab。小道具とステージ |
| System | `system_asset_field` | 362 | フィールドのチャンクとコライダー。単体で置く物ではない |
| System | `system_asset_builtin_npc` (+`_2`) | 41 | NPC の結合済みモデル (`*_combined`) |
| Parts | `parts*` 9 個 | 約 14,000 | 衣装の `.menuassets` `.model` `.mmesh` `.tex` など |
| Motion / Sound / Csv / PartsMeta | | | 置く対象外 |

キーには空白を含むものがある（ステージの多くは `crc_cafe variant`、ほかに `odogu_capsuletoy variant`、`crc_odogu_streetlight _lighton`）。キーは空白込みでそのまま渡す。

## 小道具 266 件の分類

接頭辞ごとの件数。`cooking` 49、`drink` 25、`sdacsta`（SD アクスタ）24、`nei` 18、`dessert` 15、`craneprize` 13、`shooting` 8、`capsuletoy` 7、`bowlinggame` 5、`livestage` 4、`plushtoytrain` 4、ほか 1〜3 件ずつ（スマホ、本、食器、銃、HMD、ゲーミング機器、花束、魚、街灯など）。

- 外寸の最大辺の中央値は 0.21m、9 割が 1m 以下。大きいものは `crc_odogu_beam` 9.35m、`crc_odogu_salonscreen` 7.52m、街灯とスポットライト 約 5m。
- コライダーを持つものは無い。`Animator` を持つものが 8 件（カプセルトイなど）、`LookAtConstraint` / `RotationConstraint` / `ParentConstraint` を持つものが合わせて 17 件。

## ステージ 182 件の性質

- 最大辺の中央値は 24.7m、最大は `crc_elevatedloop_collect variant` の 2,600m。1 件の生成に最大 337ms かかる。
- 127 件が `BoxCollider` を、14 件が `MeshCollider` を持つ。置くとプレイヤーの移動を遮る。
- 27 件が鏡用の `Camera` を、89 件が `BakeryPointLight` を、61 件が `MoveBGDoor` を、6 件が動画プレイヤーを持つ。
- `crc_foodtruck_*` の 15 件はステージ扱いの名前だが、屋台の小物で小道具に近い。
- `crc_salonmain_anotherstage_*` の演出用 7 件はパーティクルだけで、外寸が 0 になる。

## 実装に関わる挙動

- `BgManager.SetBg` は呼ばれるたびに `ClearBgItem` で追加済みの全アイテムを消す。場所の移動で BG が替わるとプラグインが置いた物も消える。`GameResource.Instantiate<GameObject>(key, parent, false, null)` で自前の親の下に作れば、この影響を受けない（`runtime-report.md` の「公式の小道具の確認」で確かめた）。
- `BgManager` はアイテムを名前で辞書に持ち、同じ名前で `AddBgItem` すると既存の物を返す。複数置くなら名前を一意にする。
- 衣装パーツ（Parts カタログ）の `.model` は MessagePack 形式で、生成には `TBody` が要る（`PartsModelManager.CreateModel`）。COM3D2 の `.model` を読む今のパーサーでは読めず、単体配置には別の調査が要る。

## 記録

- `official-objects/probe_odogu.tsv`、`official-objects/probe_stage.tsv`：全件の生成結果。列はキー、結果、生成時間、Renderer 数、外寸、GameObject 数、主な Component。
- `official-objects/gachapon.tsv`：表示名のある 42 件（id、表示名、アセット名、カテゴリ、Bg カタログにあるか）。
