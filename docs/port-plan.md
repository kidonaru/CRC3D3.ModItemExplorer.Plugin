# CRC3D3.ModItemExplorer.Plugin 移植計画

状態: e まで済み (6 節の 0、a〜e)。d と e の結果は `docs/experiments/runtime-report.md` の「移植版の実機確認 (手順 d)」と「仕上げの確認 (手順 e)」。残っている事象は 8 節の 12〜14。e の後に、ユーザーの指示で配置の Undo と Redo を外した (7 節の 3)。さらに、ユーザーの指示で CRC 3D 3 公式の小道具 prefab を置けるようにした (9 節)。

`W:\COM3D2_5\work\COM3D2.ModItemExplorer.Plugin` (コミット `481f99a`、v2.6.0.0) を、CRC 3D 3 の BepInEx プラグイン `CRC3D3.ModItemExplorer.Plugin` として移す。進め方はユーザーの指定どおり次の 3 段にする。

1. 移植元のコードをそのまま写す。
2. メイドの着せ替えの機能を外す。
3. Mod の読み込みとモデルの配置のコードだけを CRC 用に書き換える。

画面と動き (ウィンドウ、レイアウト、タイル表示、モード) は移植元と同じにする。前回の試作は画面を作り直して却下された。試作はブランチ `prototype` に残っていて、CRC 側で確かめた部品の出どころとして使う。

引き継ぐ決定は次のとおり。

| 項目 | 決定 |
|---|---|
| 名前 | `CRC3D3.ModItemExplorer.Plugin` |
| 開閉キー | `Alt+I` |
| Mod の読み込み先 | `<GameDir>\Mod` と、設定で足す追加のフォルダー |
| 周辺機能 | ボーンへのアタッチ、配置プリセット、手動の再読込 (自動のホットリロードは無し)。Undo/Redo は c で足し、e の後に外した (7 節の 3) |
| 対象外 | `.arc`、`.asset_bg`、MyRoom、公式の小道具以外の Prefab (9 節) |

この文書の行番号は移植元のコミット `481f99a` のもの。

## 1. ファイル表

移植元の `source/COM3D2.ModItemExplorer.Plugin/` にある `.cs` は 63 ファイル (サブモジュール `MTEUtils/`、`bin/`、`obj/` を除く)。分類は次の 6 つ。

| 分類 | 意味 | 件数 |
|---|---|---|
| そのまま | 手を入れずに使う | 6 |
| 削除 (着せ替え) | メイドの小物、衣装、無限色、カスタムパーツ、髪の長さ、メイドプリセット、一時記録、メイド情報、モーション | 9 |
| 削除 (他プラグイン連携) | MotionTimelineEditor、SceneEditor、SceneCapture、NPRShader、ExternalPreset、`MTEHack/*`、`*Client` の利用 | 17 |
| 削除 (対象外) | `.asset_bg` と NEI、MyRoom、公式 BG オブジェクト、ハンドアイテム | 8 |
| CRC 用に書き換え | 中身を CRC の実装に替える。替えた結果ファイルが消えるものを含む | 7 |
| 編集 | 残すが、着せ替えなどの分岐を削る。手順 3 で一部を書き換えるものを含む | 16 |

| ファイル | 分類 | 理由 | 削る所・替える物 |
|---|---|---|---|
| `BgObject/BgObjectAssetLoader.cs` | 削除 (対象外) | `.asset_bg` の AssetBundle を読む | |
| `BgObject/BgObjectInfo.cs` | 削除 (対象外) → 9 節で戻した | 背景オブジェクトの情報。`.asset_bg`、公式 BG、MyRoom だけが使う | |
| `BgObject/BgObjectItem.cs` | 削除 (対象外) → 9 節で戻した | 背景オブジェクトのタイル | |
| `BgObject/BgObjectNeiLoader.cs` | 削除 (対象外) | `photo_bg_object_list.nei` を `GameUty` で読む | |
| `BgObject/MyRoomObjectLoader.cs` | 削除 (対象外) | MyRoom の配置物 | |
| `BgObject/OfficialBgObjectLoader.cs` | 削除 (対象外) → 9 節で戻した | 公式 BG オブジェクト (`PhotoBGObjectData`) | |
| `COM3D2.ModItemExplorer.Plugin.cs` | CRC 用に書き換え | UnityInjector の `PluginBase` が入口 | `GUIOption` は残す。入口を BepInEx の `BaseUnityPlugin` にする (5.1 節)。`GearMenu`、`EditorStateClient` と `MaidSelectClient` の購読、`ExPresetWrapper`、`TempPresetManager` と `MaidPresetManager` の登録、`BinaryLoader`・`TextureLoader`・`PresetLoader` のキャッシュ消去を外す |
| `ColorPaletteWindow.cs` | 削除 (着せ替え) | 無限色 | |
| `Config.cs` | 編集 | 設定の型に着せ替えの値が混ざる | `animationExtend`、`colorPaletteWindow*`、`customPartsWindow*`、`customPartsPositionRange`、`customPartsAutoEditMode`、`hairLengthWindow*`、`motionWindow*`。公式を外すなら `groupOfficialItemsByMPN`。`contentMode` の既定は `メイド` を外すときに `モデル` にする。手順 3 で `PluginToggle` の既定を `Alt+I` にし、追加の Mod フォルダーのリストを足す |
| `CustomPartsData.cs` | 削除 (着せ替え) | カスタムパーツ | |
| `CustomPartsWindow.cs` | 削除 (着せ替え) | カスタムパーツ | |
| `HairLengthData.cs` | 削除 (着せ替え) | 髪の長さ | |
| `HairLengthWindow.cs` | 削除 (着せ替え) | 髪の長さ | |
| `HandItem/HandItemInfo.cs` | 削除 (対象外) | ハンドアイテム | |
| `HandItem/HandItemNeiLoader.cs` | 削除 (対象外) | ハンドアイテムの nei を `GameUty` で読む | |
| `ItemTagFilter.cs` | 編集 | タグの絞り込み。メイドプリセットのタグも見る | `maidPresetManager`、`_builtPresetVersion`、`_cachePresetVersion` とその比較 (50〜151 行の該当箇所)、`PresetItem` のタグ (220 行) |
| `MTEHack/AnimationLayerInfoField.cs` | 削除 (他プラグイン連携) | MTE のアニメレイヤー | |
| `MTEHack/ExPresetField.cs` | 削除 (他プラグイン連携) | ExternalPreset | |
| `MTEHack/ExPresetWrapper.cs` | 削除 (他プラグイン連携) | ExternalPreset | |
| `MTEHack/MaidCacheField.cs` | 削除 (他プラグイン連携) | SceneEditor のメイドキャッシュ | |
| `MTEHack/MaidManagerField.cs` | 削除 (他プラグイン連携) | SceneEditor のメイド管理 | |
| `MTEHack/MaidManagerWrapper.cs` | 削除 (他プラグイン連携) | SceneEditor のメイド管理 | |
| `MTEHack/ModelHackManagerField.cs` | 削除 (他プラグイン連携) | MTE の配置 | |
| `MTEHack/ModelHackManagerWrapper.cs` | 削除 (他プラグイン連携) | MTE の配置。Sybaris と UnityInjector のパスも見る | |
| `MTEHack/OfficialObjectInfoField.cs` | 編集 | `OfficialObjectInfoWrapper` は自前配置のデータ (`infoWrapper.fileName`) に使われている | 反射の `OfficialObjectInfoField` を削る。`OfficialObjectInfoWrapper` は名前を変えずに `ModelPlacement/` へ移す |
| `MTEHack/SceneEditorAssembly.cs` | 削除 (他プラグイン連携) | SceneEditor のアセンブリを探す | |
| `MTEHack/StudioModelManagerField.cs` | 削除 (他プラグイン連携) | MTE の配置 | |
| `MTEHack/StudioModelStatField.cs` | 編集 | `StudioModelStatWrapper` は配置 1 件の型。`SelfModelPlacer`、UI、履歴がこの型で動く | 反射の `StudioModelStatField` を削る。`StudioModelStatWrapper` は名前を変えずに `ModelPlacement/` へ移す |
| `Manager/ConfigManager.cs` | そのまま | 設定の XML の読み書き。COM3D2 に依存しない | |
| `Manager/ItemHistoryManager.cs` | そのまま | 「履歴」。配置したモデルも記録する | |
| `Manager/MaidPresetManager.cs` | 削除 (着せ替え) | メイドプリセット | |
| `Manager/MaidPropsSnapshot.cs` | 削除 (着せ替え) | 着せ替えの Undo 用の控え | |
| `Manager/ManagerBase.cs` | 編集 | 各マネージャーの基底 | `maidPresetManager`、`tempPresetManager`、`characterMgr` |
| `Manager/ModItemManager.cs` | 編集 | 一覧の木、menu のキャッシュ、検索、配置中の一覧 | 1.1 節。手順 3 で読み込み (`Load`、`LoadModItems`、`GetOrLoadModMenu`) を書き換える |
| `Manager/TempPresetManager.cs` | 削除 (着せ替え) | 一時記録 | |
| `Manager/TextureManager.cs` | CRC 用に書き換え | アイコンを `TextureLoader` (`GameUty.FileOpen`) と `TextureResource` で読む | キャッシュとワーカースレッドは残し、読み取りを試作の `ModFileIndex.Resolve`、`TexParser`、`TextureDecoder` に替える |
| `Manager/WindowManager.cs` | 編集 | ウィンドウの登録と入力の遮断 | `colorPaletteWindow`、`customPartsWindow`、`hairLengthWindow`、`motionWindow`。`GizmoRender` のロックと掴みの抑止 (`UpdateGizmoLock` と 236 行以降)。手順 3 でカメラ操作の停止を `CameraMain.inputEnabled`、NGUI の `UICamera.InputEnable` を uGUI の `EventSystem` に替え、フィールドのカーソルの解除を足す |
| `ModItemBase.cs` | 編集 | タイルの型 | `ModItemType` の `Equipped`・`Preset`・`TempPreset`・`Anm`・`BgObject` (公式を外すなら `Official`)、`MenuItem.isSelected` と `canDelete` の着用中の判定 (96〜104 行)、`colorSet` (132、257〜261 行)、`HandMenuItem`、`ModelBgObjectItem`、`PresetItem`、`AnmItem`、`maidPresetManager` |
| `ModItemWindow.cs` | 編集 | メインウィンドウ | 1.2 節 |
| `ModelOperationWindow.cs` | 編集 | モデル操作ウィンドウ | `MODEL_LAYER_NAME`、`_useInspectorHost` と `EditorStateClient` (183 行)、`TimelineLayerGateDrawer.Begin` と `End`。Inspector に任せる分岐を外し、行を常に自分で描く |
| `ModelPlacement/GizmoRenderHack.cs` | CRC 用に書き換え (削除) | COM3D2 本体の `GizmoRender` の掴み判定を止める。CRC に `GizmoRender` は無い (試作の実験 2) | 代わりは要らない |
| `ModelPlacement/ModelGizmoManager.cs` | 編集 | 配置のギズモをまとめて持つ | `GizmoHostClient` の登録と配送 (40 行、210〜355 行)。手順 3 で `StandaloneDrawHook` (`OnPostRender`) を `RenderPipelineManager.endCameraRendering` に替える |
| `ModelPlacement/ModelInspectorDrawer.cs` | 削除 (他プラグイン連携) | SceneEditor の Inspector に描く | |
| `ModelPlacement/ModelLayerRowDrawer.cs` | そのまま | レイヤーの行。CRC にも `Charactor` レイヤーがある (`NameToLayer("Charactor")` が 5 か所) | |
| `ModelPlacement/ModelMaidAttachRowDrawer.cs` | 編集 | 親メイドの行 | 手順 3 で一覧 (`MTEUtils.GetReadyMaidList`)、名前 (`status.fullNameJpStyle`)、既定 (`modItemManager.currentMaid`) を CRC に合わせる |
| `ModelPlacement/ModelMenuScript.cs` | CRC 用に書き換え | `.menu` を `GameUty.FileOpen` と `UTY` で読む | 試作の `Formats/MenuParser` (`ModelLoader` の中で使う) |
| `ModelPlacement/ModelMeshLoader.cs` | CRC 用に書き換え | `.model` を `GameUty.FileOpen` と `ImportCM.ReadMaterial` で読み、CM3D2 のシェーダーでマテリアルを作る | 試作の `Rendering/ModelLoader` |
| `ModelPlacement/ModelParentRowDrawer.cs` | そのまま | 親モデルの行 | |
| `ModelPlacement/ModelPlacementHistory.cs` | 削除 (他プラグイン連携) | 配置の操作から SceneEditor の履歴 (`HistoryClient`) に積む Undo と Redo の項目を作る | c で自前の履歴に替えたが、e の後に Undo と Redo ごと消した (7 節の 3) |
| `ModelPlacement/ModelPlacementPreset.cs` | そのまま | プリセットの XML の型 | 手順 3 で `filePath` を 1 つ足す (8 節の 3) |
| `ModelPlacement/ModelPlacementPresetProvider.cs` | 削除 (他プラグイン連携) | SceneEditor のシーンプリセット | |
| `ModelPlacement/ModelPlacerManager.cs` | 編集 | 配置先を MTE と自前に振り分ける | `mteWrapper` と MTE の分岐、`CreateBgObject`、`CreateOfficialBgObject`、`CreateMyRoomObject` |
| `ModelPlacement/ModelPlacerProvider.cs` | 削除 (他プラグイン連携) | SceneEditor のタイムラインに配置を渡す | |
| `ModelPlacement/ModelTransformRowDrawer.cs` | そのまま | 位置、回転、拡縮の行 | |
| `ModelPlacement/NprShaderLoader.cs` | 削除 (他プラグイン連携) | NPRShader プラグインのマテリアル | |
| `ModelPlacement/RuntimeAssetReload.cs` | CRC 用に書き換え (削除) | `GameUty` の検索パスを更新してから読み直す | CRC 版はファイルを毎回直接読むので要らない。新しく足したファイルは「アイテム更新」で索引に入る |
| `ModelPlacement/SceneCaptureImporter.cs` | 削除 (他プラグイン連携) | SceneCapture | |
| `ModelPlacement/SelfModelPlacer.cs` | 編集 | 自前配置の本体 (生成、選択、ハイライト、アタッチ、プリセット、ギズモ) | 1.3 節。手順 3 で読み込みと置く位置を書き換える |
| `MotionWindow.cs` | 削除 (着せ替え) | モーション | |
| `PluginInfo.cs` | 編集 | 名前、版、アイコン | `PluginFullName` を `CRC3D3.ModItemExplorer.Plugin` に、版を CRC 版の版にする。`BgObjectIconTexture` を削る |
| `PluginUtils.cs` | 編集 | 保存先のパス。BepInEx の `config` フォルダにする | 公式を外すなら `OfficialNameCsvPath` |
| `Properties/AssemblyInfo.cs` | CRC 用に書き換え (削除) | SDK 形式の csproj と `BepInEx.PluginInfoProps` がアセンブリ情報を作るので重複する | csproj が作る |
| `TimelineLayerGateDrawer.cs` | 削除 (他プラグイン連携) | SceneEditor のタイムラインのレイヤー | |

### 1.1 ModItemManager の削る所

残すもの: 一覧の木 (`rootItem`、`modRootItem`、`modelRootItem`、`searchRootItem`、`favoriteRootItem`、`historyRootItem`)、`Load` の流れ、menu のキャッシュ (`SaveMenuCache`、`LoadMenuCache`、`DeleteMenuCache`、`ResetItems`)、`GetItemByPath`、`GetItemByName`、`AddItemHistory`、`CreateModel` と `CreateMenuModel`、`DelItem` の配置中の分岐、検索 (`WildCardMatchEvaluator`、`UpdateSearchItems`)、`UpdateFavoriteItems`、`UpdateHistoryItems`、`UpdateModelItems`、`UpdateModelItem`、`GetModelBaseName`、`GetModelDisplayName`、`GetModelThum`、`Validate*`、`CollectVariationMenu`、並べ替え (`SortItemChildren`、`CompareItem`、`CompareMenu`)、`GetOrCreateDirItem`、`GetOrCreateMenuItem`、`GetOrCreateRefMenuItem`、`GetOrCreateModelMenuItem`、`GetModItemPath`、`GetMenu`、`GetLastWriteAt`、`GetRelativePath`、`RemoveItem*`、`ResetFlatView`、`OnChangedSceneLevel`。

削るもの:

- 着せ替え: `ColorSetInfo` と `_colorSetMap` と `GetOrCreateColorSetInfo`、`GetOrNullColorSetInfo`、`equippedRootItem`、`presetRootItem`、`tempPresetRootItem`、`animationLayer`、`animationLayerInfos`、`_localAnimationLayerInfos`、`animationStates`、`maidManagerWrapper`、`ApplyItem` (中の `AddItemHistory` は残す)、`isReloadingEquipment` から `WaitForEquipmentReload` まで、`ApplyMenuItem`、`CapturePropsForHistory`、`RegisterPropsHistory`、`RestoreProps`、`FindMissingFileName` (2 つ)、`ApplyColorSet`、`ApplyColorSetInternal`、`ApplyPresetItem`、`ApplyTempPreset`、`CapturePresetForHistory`、`RegisterPresetHistory`、`ApplyAnmItem`、`DelItem` の着用中・公式・Mod の分岐、`SetCurrentMaid`、`IsEquippedItem`、`GetEquippedItem`、`_warnedNotFoundEquippedItems`、`UpdatePresetItems`、`GetPresetMaidName`、`GetPresetItemPath`、`UpdateTempPresetItems`、`UpdateModPresetItems`、`UpdateModAnmItems`、`CollectColorSetMenu`、`GetEquippedItemName`、`UpdateEquippedItems`、`UpdateEquippedItemsAfterProcProp`、`UpdateEquippedItem`、`GetOrCreatePresetItem` (2 つ)、`GetOrCreateAnmItem`、`LoadOfficialAnmItems` (公式のモーションも `AnmItem` を作るので着せ替えと一緒に外す)、`ApplyHandItem` (メイドに持たせる処理)、`ThumShot`、`ThumShotInternal`、`UpdateAnimationLayerInfos`、`IsSameAnm`。
- `currentMaid` は残す。`ModelMaidAttachRowDrawer` の親メイドの既定と `SelfModelPlacer.FindAttachTargetMaid` が読むので、外すと配置の動きが変わる。メイドのモードが無くなると誰も設定しないので常に null になり、親メイドの行は一覧の先頭を選ぶ。手順 3 でこの 2 か所と一緒に CRC の探し方に替える。
- 対象外: `_bgObjectInfoMap`、`_officialBgObjectInfoMap`、`_myRoomObjectInfoMap`、`OfficialBgObjectDirName`、`OfficialMyRoomObjectDirName`、`OfficialHandItemDirName`、`CreateBgObjectModel`、`LoadOfficialBgObjectItems`、`LoadOfficialMyRoomObjectItems`、`RegisterOfficialBgObjectItems`、`LoadOfficialHandItems`、`GetOrCreateHandMenuItem`、`ApplyHandItem`、`LoadModBgObjectItems`、`RemoveStaleBgObjectItems`、`GetBgObjectInfo`、`IsBgObjectModelFileName`、`GetOrCreateModelBgObjectItem`、`GetOrCreateBgObjectItem`。
- 公式 (7 節の 1 で外すと決めた場合): `officialRootItem`、`officialMenuLoadedIndex`、`officialMenuTotalCount`、`_officialMenuFileNameList`、`LoadOfficialMenuFileNameList`、`_officialNameMap`、`LoadOfficialNameCsv`、`LoadOfficialMenuItems`、`GetOrLoadOfficialMenu`、`GetOfficialItemPath` (2 つ)、`IsVisibleMenu` と `CollectVariationMenu` の `isOfficial` の分岐。`_officialNameMap` は `GetOrCreateDirItem` がフォルダーの表示名に使っていたが、中身は同梱の `ModItemExplorer_OfficialName.csv` (公式のフォルダー名の一覧) なので、フォルダー名をそのまま表示名にする。
- 他プラグイン連携: `CreateMenuModel` の `StudioMode` の分岐。
- `LoadState` は `None`、`LoadModItems`、`CollectVariationMenu` を残す。

### 1.2 ModItemWindow の削る所

| 行 | 中身 |
|---|---|
| 49、56 | `maidTempPresetManager`、`characterMgr` |
| 63〜64、151 | カラーセットのウィンドウの矩形と `_colorSetView` |
| 84〜109 | `selectedItem` の setter のカラーセットのスクロール、`colorPaletteWindow.Close`、`customPartsWindow.Close` |
| 194〜197 | `canCreateSelectedModel` の `HandMenuItem` と `BgObjectItem`、`selectedColorSet` |
| 202〜241 | `isVariationVisible` のカラーセットの条件、`isColorSetVisible` |
| 265〜271 | `currentInfoHeight` のメイドの 2 行目。常に `INFO_HEIGHT` にする |
| 440〜453 | カラーセットのウィンドウの描画 |
| 655〜743 | メイド、一時記録、マスク、プリセットの種類、配置プラグインのコンボ、`SelectMaid`、`GetMaidComboItems`、`MaskMode` |
| 798〜806、1602〜1608 | `UIScaleClient` (SceneEditor の UI 倍率に従う)。自分の `config.uiScale` だけを使う |
| 835〜841 | `DrawColorSetWindow` |
| 853〜856、890〜1013 | `DrawMaidInfo`、`DrawSelectedMaidThumb` |
| 1031〜1041 | 「配置プラグイン」のラベルとコンボ。CRC には `ModItemExplorer` しか無い |
| 1436〜1465 | 読み込み中の表示の公式、アニメ、プリセットの段 |
| 1609〜1615 | 「公式アイテムをMPN毎に表示する」(公式を外す場合) |
| 1751〜1773 付近 | 「カスタムパーツ選択時の自動編集」「カスタムパーツの移動範囲」 |
| 1880〜1883 | メイドのモードでの `ApplyItem` |
| 2016〜2031 | `CreateSelectedModel` のプラグイン名。`SelfModelPlacer.PluginName` に固定する |
| 2078〜2145 | `DrawColorSet`、`DrawColorSetMenu` |
| 2172〜2179 | フッターの `BgObjectItem`、`Preset`、`Anm` |

`ContentMode` から `メイド` を外す。設定のモードから一覧へ戻るときの行き先 (`SetCurrentDirItem`、`NextCurrentDirItem`、`PrevCurrentDirItem`) と `Config.contentMode` の既定は `モデル` にする。バリエーションのウィンドウは「カラーセットが無いか、バリエーションが 2 つ以上」で出ていたので、カラーセットを外した後は `MenuItem` を選んでいる間いつも出す。

### 1.3 SelfModelPlacer の削る所と替える所

| 行 | 中身 | 扱い |
|---|---|---|
| 473〜695 | SceneEditor との選択、Inspector、モデル提供 (`TryRegisterHostConnections` から `OnHostSelectionChanged`) | 削る (他プラグイン連携) |
| 774〜972 | `CreateBgObject`、`CreateGameModel`、`PrepareGamePrefabInstance`、`IsOfficialPhotoPrefabName`、`CreateMyRoomObject` | 削る (対象外) |
| 1190〜1202、1303〜1308 | `ModelTimelineLayerName` と `AutoEditModeClient.Enter` | 削る (他プラグイン連携) |
| 1895〜1999 | `ResolvePlacementType`、MyRoom と `.asset_bg` の名前の判定、`RestoreModel` の Mod 以外の分岐 | 削る (対象外)。Mod の分岐だけ残す |
| 2052〜2105 | `GetPlacementXml`、`ApplyPlacementXml` (SceneEditor のシーンプリセット) | 削る (他プラグイン連携) |
| 2443〜2522 | `UpdateGizmoToolSync` (`GizmoToolClient`) | 削る (他プラグイン連携)。`ToGizmoTool` と `FromGizmoTool` は UI が使うので残す |
| 82〜147、729〜768、2106〜2224 | `CanReloadModel`、`ReloadModel`、`CreateModel`、`ApplyMenuChanges`、`DestroyAll`、`_disposables` | 手順 3 で書き換え。`ModelLoader.LoadFromMenu` が作る `ModelInstance` を配置ごとに持ち、片付けは `ModelInstance.Dispose` に任せる |
| 1180〜1188、1480〜1495 | `GetAttachedMaid`、`FindAttachTargetMaid` (`CharacterMgr.GetMaid`、`currentMaid`) | 手順 3 で書き換え。`GameMain.CharacterManager.allCharaList` から `status.guid` で探す |
| 2350〜2363 | `GetDefaultPosition` (`MainCamera.GetTargetPos()` の y を 0 にする) | 手順 3 で試作の `SpawnPoint.Default()` に替える |

`Attach` の `maid.body0.GetBone(boneName)` は残す。CRC の `TBody` にも `GetBone` があり、アタッチ先の 19 か所は体のボーンなので引ける (試作で確認。男性には `Mune_L` と `Mune_R` が無い)。

## 2. 画面の見取り図

画像は `img/img_01.jpg` と `img/img_02.jpg` (v1.0.0 の時点。今の版では「表示」がタブではなくドロップダウン)、`img/img_03.jpg`〜`img_06.jpg` (カラーパレット、カスタムパーツ、髪の長さ、モーションのウィンドウ)。説明は README の「機能詳細」とコードから起こした。

### 2.1 今の ModItemWindow

ウィンドウは 1 枚で、上から情報エリア、左のナビ、右のライブラリビュー、下のフッターが並ぶ。タイトルは `ModItemExplorer 2.6.0.0` で、閉じるとプラグインが無効になる。

情報エリアは 3 行 (メイドのモードでは 4 行)。

| 行 | メイド | モデル | 設定 |
|---|---|---|---|
| 1 | 「編集モード」[メイド][モデル][設定] 「表示」[カテゴリ▼] | 同じ | 同じ |
| 2 | メイドのサムネ、[メイド▼]、[サムネ更新]、[マスク▼] (なし、下着、水着、裸)、[プリセット▼] (服、体、服/体)、[セーブ] | [配置プラグイン▼]、[配置]、[操作]、[モデル再読込] | 「設定」 |
| 3 | [一時記録▼]、[セーブ]、[ロード]、[衣装再読込] | (無し) | (無し) |
| 4 (メイドは 3 の次) | パスの行 | パスの行 | (無し) |

- メイドが 1 人もいないと、2 行目は [メイド▼] と「メイドを呼び出してください」だけになる。
- 「表示」のカテゴリは Root、公式、Mod、着用中、配置中、Preset、一時記録、検索結果、お気に入り、履歴。中身は次のとおり。
    - 公式: `MenuDataBase` の公式の menu と、公式のフォルダー名の CSV、モーション、背景オブジェクト、マイルームオブジェクト、ハンドアイテム。
    - Mod: `Mod` 以下の `*.menu` と `mod_*.mod`、`.asset_bg`、Mod 内の `.preset` と `.anm`。
    - 着用中: 今のメイドが着ているもの。
    - 配置中: 自前配置と MTE の配置のモデル。
    - Preset: `Preset` フォルダーのメイドプリセット (メイドごとのフォルダー)。
    - 一時記録: メモリ上のメイドプリセット。
    - 検索結果、お気に入り、履歴: 検索、☆、適用したアイテムと置いたモデル。
- パスの行は [<][>]、パンくず (Root \ Mod \ …)、検索中の説明、フォルダーを開くアイコン、フラットビューの切り替え、並べ替え (基本、名前、更新日時の昇順と降順)、タグの絞り込み (すべて、部位名)、検索欄と検索アイコン。検索欄は入力が 0.5 秒止まると検索する。
- ナビは DirItem の木で、`>` で開く。幅はフッターの □ で 100〜400 に変える。
- ライブラリビューは 120×110 のタイル。サムネ、名前、右上のタグ (部位名、色つき)、緑の枠 (着用中、または配置中で選択中)、左上の x (外す)、☆ (お気に入り)。右クリックで前のフォルダーに戻る。Shift を押しながらクリックするとフォルダーを開く。中が空なら「アイテムがありません」、読み込み中は「Loading Mod Items... n/m」などを出す。
- 従属ウィンドウはメインウィンドウの右隣に並ぶ幅 100 のウィンドウで、2 つある。
    - バリエーション: 選んだ menu の `_z1` などの色違い。カラーセットが無いか、バリエーションが 2 つ以上あると出る。
    - カラーセット: `color_set` の色。押すとメイドに当てる。
- フッターは、カーソルの下のアイテムの名前と説明を出す。
- 設定のモードでは、ライブラリビューの場所に設定画面を出す。項目は UI 倍率、公式アイテムをMPN毎に表示、ModアイテムをMPN毎に表示、選択時の詳細ログ、説明欄も検索、アイテム名とタグの背景透過度、フラットビューの基本アイテム数、履歴の最大保存数と履歴のクリア、配置モデルの既定レイヤー、モデル選択時のハイライト、カスタムパーツの自動編集と移動範囲、重複ファイルチェック (`*.menu`、`*.mod`、`*.model`、`*.tex` など) と出力、アイテム更新、設定をリセット、キャッシュを再構築。

### 2.2 今の ModelOperationWindow

タイトルは「モデル操作」。モデルのモードの間だけ出て、閉じてもモデルのモードに戻ると出直す。

- タブの行: [操作][プリセット]、操作タブのときだけ [モデル再読込]、右端に [リセット] (確認のダイアログを出してすべて消す)。
- 操作タブ: SceneEditor のタイムラインのレイヤーの注意、配置中のモデルの一覧 (サムネ、表示のチェック、名前 (押すと選ぶ。選択中は緑)、x)、区切り線。SceneEditor の Inspector が使えない間は、続けて次の行を描く。
    - ギズモ (なし、移動、回転、拡縮、ローカルとワールド)
    - 表示対象 (すべて表示、選択中)
    - 位置、回転、拡縮 (X、Y、Z のラベルのドラッグと数値の入力、R でリセット)、XYZ連動
    - 親メイド (メイドと部位)、親モデル、レイヤー (Default、Charactor)
- 選んでいなければ「モデルを選択してください」と出す。
- プリセットタブ: [名前][保存]、一覧の行ごとに名前 (押すと名前の欄に入る)、[読込]、[削除]。無ければ「プリセットがありません」と出す。
- ギズモの種類は Z、X、C のキーでも切り替わる。
- 移植元には Undo と Redo のボタンもキーも無い。履歴は `HistoryClient` で SceneEditor の履歴に積むだけで、SceneEditor が無いと何も積まない。

### 2.3 モデルだけの CRC 版の画面

残るものと消えるものは次のとおり。

| 部分 | CRC 版 |
|---|---|
| 編集モード | [モデル][設定]。メイドは消える |
| 表示のカテゴリ | Root、Mod、配置中、検索結果、お気に入り、履歴。公式は 7 節の 1 で決める |
| 2 行目 | [配置]、[操作]、[モデル再読込]。配置プラグインのコンボは消える |
| 3 行目 (メイド) | 消える |
| パスの行、ナビ、ライブラリビュー、フッター | そのまま |
| タイルの緑の枠 | 配置中の一覧で選択中のモデルにだけ出る (着用中が無いため) |
| タイルの x | 配置中の一覧にだけ出る |
| バリエーションのウィンドウ | 残る。ダブルクリックでそのバリエーションを置く |
| カラーセットのウィンドウ | 消える (メイドに当てる機能のため) |
| 設定画面 | カスタムパーツの 2 行と、公式を外すなら「公式アイテムをMPN毎に表示」が消える。追加の Mod フォルダーの行が増える。重複ファイルチェックは索引から出す |
| モデル操作ウィンドウ | タイムラインの注意が消え、ギズモから下の行を常に描く (移植元で SceneEditor が無いときと同じ並び)。Undo と Redo は無い (移植元にもボタンとキーが無い)。最小と既定の幅は移植元と同じ 380 |
| プリセットタブ | 移植元に無い動き (2026-12-11)。一覧の行は PostEffects に合わせて [名前][既定][削除] にし、[読込] は外す。名前を押すと読み込んで名前の欄に入れる。[既定] で選んだプリセットは、`SceneWorld` を読み込むたびに Mod の索引ができてから適用する (配置はシーンを替えると消えるため)。選択中の [既定] をもう一度押すか、そのプリセットを削除すると解除する |
| カラーパレット、カスタムパーツ、髪の長さ、モーションのウィンドウ | 消える |

```
┌ ModItemExplorer 0.1.0 ─────────────────────────────────── x ┐ ┌──────┐
│ 編集モード [モデル][設定]  表示 [Mod        ▼]               │ │バリエ │
│ [配置] [操作] [モデル再読込]                                 │ │ーション│
│ [<][>] Root \ Mod \ ぐるぐるクマ  [開く][平][並▼][すべて▼][____][検索]│ │      │
├──────────┬──────────────────────────────────┤ │      │
│ v Mod     │ [タイル][タイル][タイル][タイル][タイル]  │ │      │
│   > 作者A │ [タイル][タイル][タイル][タイル][タイル]  │ │      │
│   > 作者B │                                    │ │      │
├──────────┴──────────────────────────────────┤ └──────┘
│ 立派なズッキーニ (説明)                                   □ │
└──────────────────────────────────────────────┘
```

### 2.4 メイドのモードから引き継ぐもの

タイルを押してからモデルが置かれるまでの流れは、メイドのモードとは別の道を通る。

1. `DrawTileView` のクリックで、次のフレームに `selectedItem` を入れて `OnItemSelected` を呼ぶ。フォルダーなら移動する。配置中のアイテムなら `SelectModel` でモデル操作ウィンドウの選択と合わせる。
2. 続けて `CheckItemDoubleClick` がモデルのモードのダブルクリックを見て、`CreateSelectedModel` を呼ぶ。1 回目のクリックなら `ModItemManager.PreviewModel` で仮配置にする (移植元に無い動き。2026-12-11)。[配置] ボタンも `CreateSelectedModel` を呼ぶ。バリエーションは 1 回目で仮配置、ダブルクリックで `CheckVariationDoubleClick` から置く。
3. `ModItemManager.CreateModel` は `PreviewModel` で仮配置を出し (同じモデルを仮配置中なら読み直さない)、`SelfModelPlacer.CommitPreview` で仮配置の位置のまま `RegisterCreatedModel` に渡す。`RegisterCreatedModel` はラッパーを作ってギズモを付け、選ぶ。仮配置は層 29 に置き、`PreviewView` がゲームのカメラに重ねた Overlay カメラだけで描く。ゲームのカメラの深度に仮配置が入らないので、`PreviewView` が画面中心の深度を `AsyncGPUReadback` で読み、見えている面の点を求める。`SelfModelPlacer.Update` は毎フレーム仮配置をその点へ動かし、深度が読めないときは `SpawnPoint.Default()` (BackGround 層のコライダーかプレイヤーの足の高さの水平面にレイが先に当たる点) を使う。見せ方は選択のハイライトの明滅。
4. 戻ると `UpdateModelItems` が配置中の一覧を作り直し、`AddItemHistory` が履歴に積み、`ModelOperationWindow.Activate` がウィンドウを前に出す。

メイドの機能を外しても、モデルの道で要るものは次の 5 つだけ。

- `AddItemHistory` は `ApplyItem` の隣にあるが、`CreateModel` も使うので残す。
- `config.contentMode` の既定が `メイド` なので、`モデル` にする。
- `MenuItem.isSelected` と `canDelete` は着用中の判定なので、配置中以外では `false` にする。
- `ModelMaidAttachRowDrawer` と `FindAttachTargetMaid` が `ModItemManager.currentMaid` を既定に使う。一覧の先頭のキャラか null にする。
- 情報エリアの高さが今のメイドで変わるので、常に 3 行にする。

## 3. COM3D2 だけにある API の対応表

残すファイルと編集するファイルで使っているものを並べる。消すファイルの中だけで使うもの (`TBody.MaskMode`、`CharacterMgr.Preset`、`MaidProp`、`PhotoBGObjectData`、ExternalPreset など) は載せない。CRC の欄の出どころは、ワークスペースの `CLAUDE.md`、試作 (ブランチ `prototype`) の `docs/design.md` と `docs/experiments/*.md` と `src/**`、`D:\CRC 3D 3\work\Assembly-CSharp\`。

| API | 使っている所 | CRC での置き換え |
|---|---|---|
| UnityInjector の `PluginBase`、`PluginFilter`、`PluginName`、`PluginVersion` | 入口 | BepInEx の `BaseUnityPlugin` と `[BepInPlugin]` |
| `MTEUtils.GearMenu` (中で `GameMain` と `UTY`) | 入口 | 削る。開閉は Alt+I だけにする |
| シーン名 `"SceneTitle"` でプラグインを閉じる | 入口の `OnChangedSceneLevel` | CRC のタイトルも `SceneTitle` なので変えない (実機のビルド設定の `Assets/Scene/SceneTitle.unity`。CRC の `CRC.UI.ConfigManager` も同じ名前で比べる)。片付けは `LoadSceneMode.Single` のときだけにする (追加読み込みで配置を消さないため。試作と同じ) |
| `UTY.gameProjectPath` と `MTEUtils.ModDirPath` | `ModItemManager` (`modRootItem.fullPath`、`LoadModItems`、`CollectVariationMenu`、`DumpDuplicatedModsInternal`) | `BepInEx.Paths.GameRootPath` + `Mod` と、設定の追加フォルダー。無ければ `Mod` を作る |
| `Directory.GetFiles(ModDirPath, ...)` | `LoadModItems`、`DumpDuplicatedModsInternal` | `ModFileIndexBuilder.Build(roots)` の `FilesWithExtension(".menu")`。重複の出力は、移植元と同じくパスの一覧をファイル名でまとめる (`FilesWithExtension` に `*.menu` などの `*` を除いて渡す)。シンボリックリンクとジャンクションをたどる。索引は `Load` のワーカーの初めに作り直し、`ModItemManager.modFileIndex` に持つ |
| `ModMenuLoader.LoadDirect` → `BinaryLoader.ReadAFileBase` → `GameUty.FileOpen` (`AFileBase`) | `GetOrLoadModMenu`、`GetOrLoadOfficialMenu` | `MTEUtilsCrc/ModMenuLoader.cs` で、フルパスを `File.ReadAllBytes` で読む |
| `UTY.GetStringCom`、`UTY.GetStringList` | `ModMenuLoader` | 同じファイルの中の小さな関数 |
| `MenuInfo.partsColorId` (`MaidParts.PARTS_COLOR`)、`ToPartsColorId` | `MenuInfo`、`Extensions` | 削る。CRC の `PARTS_COLOR` は `MaidInfinityColor` の中にあり、使うのは無限色だけ |
| `MenuDataBase` と `MTEUtils.ExecuteAfterMenuDataBaseReady` | `ModItemManager.Load` | 待たずにワーカーを始める |
| `TextureLoader.LoadTextureFile` (`GameUty.FileOpen`) と `TextureResource.CreateTexture2D` | `TextureManager` | `ModFileIndex.Resolve` + `TexParser.Parse` (ワーカー) + `TextureDecoder.Decode` (メインスレッド) |
| `ModelMenuScript.Load` (`GameUty.FileOpen`、`UTY`) | `SelfModelPlacer.CreateModel`、`ReloadModel` | `ModelLoader.LoadFromMenu(path, index, textures)` (中で `MenuParser`) |
| `ModelMeshLoader.LoadMesh` (`GameUty.FileOpen`、`ImportCM.ReadMaterial`) | 同上 | `ModelLoader` (`ModelParser`、`MaterialFactory`、`MaterialRules`)。CM3D2 のシェーダーは CRC に無いので `MyURP/*` に替える |
| `ImportCM.LoadMaterial`、`ImportCM.TryCreateTexture`、`MTEUtils.IsExistentFile` | `ApplyMenuChanges` | `ModelLoader` が同じスロットのマテリアルとテクスチャの変更を当てる。テクスチャは `TextureStore` (CRC の toon テクスチャは `GameResource` から借りる)。Mod から読んだテクスチャの繰り返しは、COM3D2 の ShaderServant と WrapModeExtend が `ImportCM.ReadMaterial` に入れていた規則に合わせ、`gp03_` のマテリアルだけ Clamp、ほかは Repeat にする (`MaterialRules.WrapModeOf`)。本体の Clamp のままだと、オフセットが 1 の `.mate` (CB750F の NPR の部品など) で模様が端の 1 色になる |
| `RuntimeAssetReload.RefreshSearchPath` (`GameUty`) | `ReloadModel` | 要らない |
| `GameMain.Instance.MainCamera.GetTargetPos()` | `GetDefaultPosition` | `SpawnPoint.Default()`。CRC の床は y = 0 ではなく、一人称では `targetPosition` が原点のまま |
| `GameMain.Instance.MainCamera.GetControl` と `SetControl` | `WindowManager.UpdateCameraControl` | `GameMain.MainCamera` (static) の `inputEnabled` |
| NGUI の `UICamera.InputEnable` | `WindowManager.UpdateUIInput` | uGUI の `EventSystem.current.enabled` |
| `GizmoRender.global_control_lock`、`GizmoRenderHack` | `WindowManager.UpdateGizmoLock` と掴みの抑止 | 削る (CRC に無い) |
| (無い) フィールドのカーソルのロック | (無い) | `FieldCursorRule` でウィンドウの表示中だけ外す |
| (無い) ギズモを掴んでいる間のカメラ | (無い) | CRC のカメラは左ドラッグで回るので、`WindowManager.UpdateInputBlock` は `ModelGizmoManager.isDragging` の間もカメラとゲーム UI を止める (試作と同じ) |
| (無い) キー入力がゲームに届く | (無い) | `GameHotkeyGuard` で `CRC.InputManager` と `Scourt.Utility.InputUtility` の `GetKey*` を止める |
| `Camera.OnPostRender` (`StandaloneDrawHook`) | `ModelGizmoManager` | `RenderPipelineManager.endCameraRendering` で `Camera.main` のときだけ描く (URP では `OnPostRender` が呼ばれない) |
| `GameMain.Instance.CharacterMgr.GetMaid(guid)` | `GetAttachedMaid`、`FindAttachTargetMaid` | `GameMain.CharacterManager.allCharaList` から `status.guid` で探す |
| `MTEUtils.GetReadyMaidList()` (`CharacterMgr`) | `ModelMaidAttachRowDrawer` | `MTEUtilsCrc` で `allCharaList` のうち `body0.m_trBones` のあるキャラを返す。男性を入れるかは 7 節の 5 |
| `maid.status.fullNameJpStyle` | `ModelMaidAttachRowDrawer` | `status.lastName` + `status.firstName`。無ければ guid の先頭 |
| `GameMain.Instance.CharacterMgr` | `ManagerBase` | 削る (使う所が消える) |
| `GameMain.Instance.StartCoroutine` (`MTEUtils.ExecuteNextFrame`) | `ModItemWindow` | `MTEUtilsCrc` でプラグインの `MonoBehaviour` の `StartCoroutine` を使う |
| `SystemDialog.OnClick` (`MTEUtils.ShowConfirmDialog`) | `ModItemWindow`、`ModelOperationWindow` | `MTEUtilsCrc` で `Action` を受ける版。中身は同じく `DialogPopupWindow` |
| `GameMain.Instance.SysDlg.Close()` | `ModItemWindow` の確認のダイアログの「はい」 | 削る。CRC に `SysDlg` は無く、確認は `DialogPopupWindow` が自分で閉じる |
| `HistoryClient` (SceneEditor の履歴) | `ModelPlacementHistory` | 削る。配置の Undo と Redo は持たない (7 節の 3) |
| `GizmoHostClient`、`InspectorHostClient`、`ModelSelectClient`、`ModelProviderClient`、`GizmoToolClient`、`AutoEditModeClient`、`TimelineLayerGateClient`、`EditorStateClient`、`MaidSelectClient`、`UIScaleClient` | 入口、`SelfModelPlacer`、`ModelGizmoManager`、2 つのウィンドウ | プラグインのコードからは削る。`UIScaleClient.Resolve(config.uiScale)` は相手がいないときの値の `GUIScale.ClampScale(config.uiScale)` にする。リンクする MTEUtils のファイルが呼ぶ分は試作の `MTEUtilsCrc/HostClients.cs` の「相手がいない」版で足りる |
| 設定の保存先 `UnityInjector\Config` | `PluginUtils` | BepInEx の `config` フォルダ (`BepInEx\config\`) にする。他の CRC3D3 プラグインと揃え、更新で消えないようにする |
| `MPN`、`MaidPartType` の変換 | `MenuInfo`、タグ、MPN ごとの表示 | そのまま。CRC にも `MPN` があり、`MaidPartUtils` が使う `MPN.null_mpn` もある |
| 旧 Input API (`KeyBind`、`Input.mousePosition`) | 設定のキー、ギズモ | そのまま動く。CRC に `Unity.InputSystem` は読み込まれていない |

## 4. 試作の再利用

方針は、移植元に同じ機能があればそちらを使い、COM3D2 に依存する所と URP で動かない所だけを試作で替えること。

| 試作のモジュール | 使い方 | 置き換える移植元 | 理由 |
|---|---|---|---|
| `Formats/*` (`BinReader`、`MenuParser`、`ModelParser`、`MateParser`、`TexParser`、`PmatParser`、`ParseResult`、`TailClassifier`) | そのまま | `ModelMenuScript`、`ModelMeshLoader` と `TextureLoader` の読み取り | `GameUty` と、`.model` を読む `ImportCM` の関数が CRC に無い。コーパス全体で確かめてある (`CorpusTests`) |
| `Files/ModFileIndex`、`ModFileIndexBuilder` | そのまま | `MTEUtils.ModDirPath` と `Directory.GetFiles`、`GameUty` の名前での解決、`IsExistentFile` | 複数のルート、シンボリックリンク、同じ名前なら近いフォルダーを選ぶ規則が要る |
| `Files/AtomicFile` | 使わない | | 移植元の `SaveMenuCache` と `SavePreset` が自分で一時ファイルから置き換える |
| `Catalog/*` (`MenuCatalog`、`MenuCatalogLoader`、`MenuCache`、`MenuItem`) | 使わない | | 一覧、キャッシュ、木は移植元の `ModItemManager` と `MenuInfo` のキャッシュを使う。替えるのは読み取りだけ |
| `Library/ModLibrary` | 使わない | | ワーカーで読み直す仕組みは `ModItemManager.Load` にある。索引は `ModItemManager` が持ち、`SelfModelPlacer` と `TextureManager` が引く |
| `Rendering/*` (`ModelLoader`、`ModelInstance`、`MaterialFactory`、`Rules/MaterialRules`、`TextureStore`、`TextureDecoder`、`ObjectNames`) | そのまま | `ModelMeshLoader`、`ApplyMenuChanges`、`NprShaderLoader`、`_disposables` | URP で描くには `MyURP` のシェーダーの規則が要る。`TextureStore` は CRC の toon テクスチャを借りて返す。`ModelInstance.Dispose` が Mesh、Material、テクスチャを片付ける (実機で漏れ 0 を確認済み) |
| `Gizmo/GizmoDriver` | `endCameraRendering` の購読の仕方だけ | `ModelGizmoManager.StandaloneDrawHook` | URP では `OnPostRender` が呼ばれない (実験 2)。掴む判定とドラッグは移植元の `ModelGizmoManager` を使う |
| `Input/GameHotkeyGuard`、`HotkeyInputRule` | ロガーの呼び方だけ替えて使う | (移植元に無い) | Alt+I と入力欄の打鍵が CRC のゲーム操作に届く。COM3D2 では要らなかった |
| `Input/FieldCursorRule` | そのまま。`WindowManager` から呼ぶ | (移植元に無い) | CRC はフィールドの移動中にカーソルをロックするので、ウィンドウを押せない |
| `Input/ToggleKeyRule` | 使わない | | 開閉キーは移植元の `Config.keyBinds` で足りる |
| `Placement/SpawnPoint` | そのまま | `SelfModelPlacer.GetDefaultPosition` | CRC の床は y = 0 ではない。一人称では注視点が原点のまま |
| `Placement/PlacementManager` (追従のアタッチ、プリセット、Undo/Redo、シーンの切り替えの片付け)、`PlacedModel`、`State/*` | 使わない | | 移植元の `SelfModelPlacer`、`ModelPlacementHistory`、`ModelPlacementPreset`、`ModelMaidAttachRowDrawer`、`ModelParentRowDrawer`、`OnChangedSceneLevel` の `DeleteAll` に同じ機能がある。追従のアタッチは、8 節の 2 が実機で問題になったときの代わりの案として残す |
| (新しく書く) 配置の Undo の積み場 | 作らない | `HistoryClient` の登録先 | c で `ModelPlacementUndoStack` として足したが、e の後に Undo と Redo ごと消した (7 節の 3) |
| `UI/*` (`ExplorerWindow*`、`IconCache`、`SelectionHighlight`、`Rules/*`) | 使わない | | 画面は移植元を使う。`UI/WindowManager` のカメラ、`EventSystem`、カーソルの部分だけを移植元の `WindowManager` に入れる |
| `Settings/*` | 使わない | | 設定は移植元の `Config` と `ConfigManager`。追加の Mod フォルダーは `Config` に足す |
| `Diagnostics/RuntimeChecks*` | 書き直して使う | | `Census()` (`MIE:` の Mesh、Material、Texture2D、GameObject と `TextureStore` の数) はそのまま使う。寿命のループは `SelfModelPlacer` の API で書き直す |
| `MTEUtilsCrc/*` | 足して使う | MTEUtils の `MTEUtils.cs`、`*Client.cs`、`Extensions.cs`、`ModMenuLoader.cs` | 5.3 節 |

## 5. ビルドの土台

### 5.1 入口

| | 移植元 | CRC 版 |
|---|---|---|
| 型 | `ModItemExplorer : PluginBase` (UnityInjector) | `ModItemExplorer : BaseUnityPlugin` (BepInEx) |
| 属性 | `PluginFilter("COM3D2x64")`、`PluginName`、`PluginVersion` | `[BepInPlugin(GUID, 名前, 版)]`。値は `BepInEx.PluginInfoProps` の `MyPluginInfo` |
| 寿命の関数 | `Awake`、`Start`、`Update`、`LateUpdate`、`OnGUI`、`OnApplicationQuit`、`OnDestroy` | 同じ名前のまま使える。`Awake` の `DontDestroyOnLoad(this)` は要らない (BepInEx の管理 GameObject は `HideManagerGameObject = true` で残る) |
| ログ | `MTEUtils` の既定の出力 | `MTEUtils.logOutput` を BepInEx の `Logger` に差し替える (試作と同じ) |
| 開閉 | `Alt+M` と歯車メニュー | `Alt+I` だけ。`GameHotkeyGuard.Install` で CRC に届かせない |
| 足すもの | | `Awake` で `GameHotkeyGuard.Install`、`OnDestroy` で `Uninstall` |

`using BepInEx;` を書くと、移植元の `PluginInfo` と `BepInEx.PluginInfo` の名前がぶつかる。入口のファイルだけ別名か完全名で書く。

### 5.2 csproj

試作の `CRC3D3.ModItemExplorer.Plugin.csproj` をそのまま土台にする。

- `netstandard2.1`、`EnableDefaultCompileItems=false`、`Compile Include="src/**/*.cs"`。
- 参照: `BepInEx.Core` 5 (Harmony を含む)、`BepInEx.PluginInfoProps`、`UnityEngine.Modules` 2022.3.62、公開化した `Assembly-CSharp`、`UnityEngine.UI` (`EventSystem`)、`WfSystem.FileSystem` と `Unity.ResourceManager` (`GameResource`)、`WfSystem.Serialization` (`status.guid`)。
- 配備の `-p:Deploy=true` と `GameDir` の検査はそのまま。
- 移植元の `System.Windows.Forms`、ExternalPreset、ExternalSaveData、UnityInjector の参照は持ち込まない。

### 5.3 MTEUtils

サブモジュールのコミットを比べた結果は次のとおり。

| | コミット | 
|---|---|
| 移植元 (`source/COM3D2.ModItemExplorer.Plugin/MTEUtils`) | `6d52afa` |
| 試作 (`MTEUtils`、リポジトリ直下) | `0562d14`。`6d52afa` の 9 コミット後 |

差分は `BodySlotUtils.cs` (新規)、`DialogPopupWindow.cs` (入れ子のモーダルのエラーの修正)、`GUIComboBox.cs`、`GUIView.cs` (ツールチップの引数と `CalcSizeCached`)、`PostEffectData.cs`、`PostEffectsClient.cs`、`TooltipDrawer.cs` で、公開の関数は足しただけ。`0562d14` のまま使う。`GUIView.DrawToggle` に引数の違う版が増えたので、呼び出しがあいまいだというエラーが出たら `6d52afa` に戻す。

リンクするファイルは、試作の 25 ファイルに 8 ファイルを足した 33 ファイル。

- 試作のまま: `ColorExtensions`、`ColorPickerWindow`、`ComboBoxPopupWindow`、`CurveData`、`CurveEditorWindow`、`DialogPopupWindow`、`DockableWindowBase`、`GUICache`、`GUIComboBox`、`GUIScale`、`GUITreeView`、`GUIView`、`IGUIWindow`、`IScreenScalableWindow`、`ITabVisibleWindow`、`KeyBind`、`ManagerRegistry`、`ResizeCursor`、`TabBarDrawer`、`TabBarLayout`、`TooltipDrawer`、`TransformCache`、`TransformGizmo`、`WindowManagerBase`、`WindowResizeController`。
- 足す: `GizmoToolRowDrawer`、`GizmoTargetRowDrawer`、`UIScaleSliderRow`、`MainThreadDispatcher`、`MaidPartType`、`MaidPartUtils`、`MPNUtils`、`BinaryExtensions`。どれも CRC にない API を使っていない (`MPN` は CRC にもある)。

`src/MTEUtilsCrc/` に置く代わりのファイルは次の 4 つ。名前空間は上流と同じ `COM3D2.MotionTimelineEditor`。

| ファイル | 代わりにする上流のファイル | 中身 |
|---|---|---|
| `MTEUtils.cs` (試作にある) | `MTEUtils.cs` | 試作の版に、移植元が使う `ExecuteNextFrame`、`EnqueueAction` (`MainThreadDispatcher`)、`ShowDialog`、`ShowConfirmDialog` (`Action` 版)、CRC 版の `GetReadyMaidList` を足す。`GetNormalizedEulerAngles` はカスタムパーツだけ、`AssertNull` は c で消す `GizmoRenderHack` だけが使っていたので足さない。`ModDirPath`、`PresetDirPath`、`IsExistentFile`、`ExecuteAfterMenuDataBaseReady`、`ExecuteAfterProcProp`、`GetPresetTypeName` は足さない |
| `HostClients.cs` (試作にある) | `*Client.cs` | そのまま。リンクしたファイルとプラグインが呼ばなくなった型 (`AutoEditModeClient`、`EditorStateClient`、`TimelineLayerGateClient`、`UIScaleClient`) は消す。`HistoryClient` は c の 7 番目で消す |
| `Extensions.cs` (新規) | `Extensions.cs` | 上流の `GetOrCreate` と `GetOrDefault` だけの写し。移植元は `GetOrDefault` を 20 か所、`GetOrCreate` を 6 か所で使う。上流のほかの拡張は COM3D2 にしかない型 (`IKDragPoint`、`FingerBlend`、`UltimateOrbitCamera` など) を使うか、誰も呼ばない |
| `ModMenuLoader.cs` (新規) | `ModMenuLoader.cs`、`BinaryLoader.cs` | `MenuInfo` と、フルパスから読む `ModMenuLoader.LoadDirect`。`partsColorId` と、公式を外して使わなくなった `isOfficial` を除き、`filePath` (フルパス) を足し、`CacheVersion` を上げる。コマンドの分割は `Formats/MenuParser` の `GetStringCom` と `GetStringList` を `internal` にして使う。名前から引く `Load` とそのキャッシュ (`ClearCache`)、`mod_*.mod` を読む `LoadModDirect` は持ち込まない (7 節の 4 で `mod_*.mod` を一覧に出さない) |

リンクしないもの: `AnimationLayerInfo`、`BinaryLoader`、`BodySlotUtils`、`BoneUtils`、`CustomFieldBase`、`GearMenu`、`NaturalStringComparer`、`ParallelHelper`、`PostEffect*`、`PresetLoader`、`TextureLoader`、`TexturePickerWindow`、`TextureUtils`、全部の `*Client.cs`、`Extensions.cs` と `ModMenuLoader.cs` と `MTEUtils.cs` の上流の版。

### 5.4 テストプロジェクト

`tests/CRC3D3.ModItemExplorer.Plugin.Tests` は、残す試作のモジュールのテストだけを残す。

- 残す: `CorpusTests`、`MenuParserTests`、`ModelParserTests`、`MateParserTests`、`TexParserTests`、`MaterialRulesTests`、`ModFileIndexTests` と、補助の `Bytes`、`TempDir`。`CorpusTests` は `Catalog` で一覧とキャッシュの時間も測っていたので、その部分を消して解析と報告だけにする。
- 消す: `MenuCatalogTests`、`HistoryTests`、`PresetStoreTests`、`UiRulesTests`。csproj の `Catalog`、`Placement/State`、`UI/Rules` のリンクも消す。
- 足す: なし。c で配置の Undo の積み場のテストを足したが、e の後に Undo と Redo と一緒に消した。

## 6. コミットの順序

作業はブランチ `main` で行う (このリポジトリの `CLAUDE.md` の決まり)。`main` は `prototype` と同じコミット `192d4ca` に、この計画のコミットを足したところから始める。

### 0. 試作の使わない部分を main から外す

| コミット | 外すもの | 確かめ方 |
|---|---|---|
| `chore: 移植で使わない試作のコードを main から外す` | `src/Catalog`、`src/Library`、`src/Placement` (`SpawnPoint.cs` を除く)、`src/Gizmo`、`src/UI`、`src/Settings`、`src/Diagnostics`、`src/Plugin.cs`、`src/Input/GameHotkeyGuard.cs` (`Plugin.Log` を使うので一度外し、c の 3 番目で戻す)、`src/Input/ToggleKeyRule.cs`、`src/Files/AtomicFile.cs`、5.4 節の消すテスト。`docs/design.md` は却下した画面の設計なので外す。`CLAUDE.md` は、構成の表を `docs/port-plan.md` に向け、`Catalog`・`Placement/State`・`UI/Rules` を挙げた決まりと、「移植元のコメントもコピー時に直すか消す」の行を直す (手順 1 はそのまま写すので、コメントは e でまとめて直す)。`docs/experiments/` は残す | `dotnet build` と `dotnet test` が通る。残る `Formats`、`Files`、`Rendering`、`SpawnPoint`、`Input` の 2 つの規則、`MTEUtilsCrc` は単独でコンパイルできる |

試作のコードは `prototype` に残るので、この削除は戻せる。

### a. 移植元をそのまま写す (手順 1)

| コミット | 中身 | 確かめ方 |
|---|---|---|
| `chore: 移植元の v2.6.0.0 のコードをそのまま写す` | 移植元のコミット `481f99a` の 63 ファイルを、`source/COM3D2.ModItemExplorer.Plugin/` からの相対パスのまま `src/` に写す。写すスクリプト `tools/port/copy-source.ps1` と、エラーの一覧を作る `tools/port/build-errors.ps1` も入れる | スクリプトが、写した 63 ファイルと `git -C <移植元> show 481f99a:<パス>` のバイト列が同じことを確かめる。**このコミットからビルドは通らない** (UnityInjector、`GameUty` などが無い)。エラーの一覧を `tools/port/build-errors.txt` に控える |

### b. 外す (手順 2)

ビルドは通らないままなので、各コミットの確かめ方は次の 2 つにする。

- 外した型とメンバーの名前の一覧を作り、`src/` に参照が 0 件であることを `rg -w` で確かめる。後のコミットで外すメンバーのコメントに名前が残るのは数えない。
- `tools/port/build-errors.ps1` でビルドのエラーを見つからない名前ごとにまとめる。前のコミットより増えていないこと、残りが 3 節の COM3D2 の API とまだリンクしていない MTEUtils の型だけであることを確かめる。

csc は宣言 (型、フィールド、引数の型) にエラーがあると、メソッドの中身を調べずに止まる。`dotnet build` のエラーだけを数えると、宣言のエラーを消したコミットで中身のエラーが新しく出て、増えたように見える。そこで `build-errors.ps1` は `dotnet build` から csc の引数だけを取り、Roslyn で同じコンパイルを作って全部のエラーを出す (`tools/port/diagnostics/`)。

| コミット | 中身 |
|---|---|
| `refactor: 着せ替えのファイルを外す` | 削除 (着せ替え) の 9 ファイルと、残すファイルのうちそれらの型を使うメンバー (メイドプリセット、一時記録、装備の Undo の控え、従属ウィンドウを呼ぶ適用処理、カラーセットの適用と描画、メイドの情報の行) と、消したメンバーを呼ぶ文。ファイルだけを消すと残すファイルからの参照が見つからない名前として増えるので、参照する側も同じコミットで外す |
| `refactor: 残すファイルから着せ替えの分岐を外す` | 1 節の編集のうち、上で外していない着せ替えの分 (`ModItemManager`、`ModItemWindow`、`ModItemBase`、`ItemTagFilter`、`ManagerBase`、`WindowManager`、`Config`、入口) |
| `refactor: ほかのプラグインとの連携を外す` | 削除 (他プラグイン連携) の 16 ファイル。`StudioModelStatWrapper` と `OfficialObjectInfoWrapper` を `ModelPlacement/` に移す。`SelfModelPlacer`、`ModelGizmoManager`、`ModelPlacerManager`、2 つのウィンドウ、入口の `*Client` の利用を外す。`HistoryClient` の呼び出しは残す (c の 6 で自前に替える) |
| `refactor: 対象外の背景オブジェクト・MyRoom・ハンドアイテム・公式を外す` | 削除 (対象外) の 8 ファイルと、`ModItemManager`、`ModItemBase`、`SelfModelPlacer`、`ModelPlacerManager`、`ModItemWindow`、`PluginInfo`、`PluginUtils` の該当部分。公式は 7 節の 1 の答えに従う |

### c. CRC 用に書き換える (手順 3)

| コミット | 中身 | 確かめ方 |
|---|---|---|
| `refactor: 名前空間を CRC3D3.ModItemExplorer.Plugin にする` | `namespace COM3D2.ModItemExplorer.Plugin` を置き換えるだけ | 差分が名前空間の行だけであること |
| `build: MTEUtils のリンクと MTEUtilsCrc の代わりを足す` | 5.3 節のリンクと 4 つのファイル。`Properties/AssemblyInfo.cs` を消す | エラーの一覧から MTEUtils の型が消える |
| `feat: BepInEx から起動し、Alt+I で開く` | 入口 (5.1 節)。`GameHotkeyGuard` を `prototype` から戻し、ログを `MTEUtils.LogError` などに替える。`Config` の既定 (`Alt+I`。`contentMode` の既定の `モデル` は b の 2 番目で済んでいる)。タイトルのシーン名と `LoadSceneMode.Single` | エラーの一覧から UnityInjector が消える |
| `feat: Mod フォルダーと追加のフォルダーから .menu を一覧にする` | `ModItemManager.Load` のワーカーの初めに索引を作る。`LoadModItems`、`GetOrLoadModMenu`、`DumpDuplicatedMods`、`modRootItem` のパス。`TextureManager` のアイコン。設定の追加フォルダーの行。`IsVisibleMenu` の絞り込み (7 節の 4) | エラーの一覧から `GameUty`、`UTY`、`TextureResource` が消える |
| `feat: 選んだ .menu を URP のマテリアルで置く` | `SelfModelPlacer` の `CreateModel`、`ReloadModel` を `ModelLoader` と `TextureStore` に替え、`ModelInstance` を配置ごとに持つ。`SpawnPoint`。アタッチのキャラの探し方。`ModelMaidAttachRowDrawer`。`ModelMenuScript`、`ModelMeshLoader`、`RuntimeAssetReload` を消す。置くときは押したアイテムのフルパスを使い、プリセットに `filePath` を足す (8 節の 3)。モデル再読込で `.tex` を読み直す (8 節の 10)。外から破棄された配置の片付け (8 節の 2) | エラーの一覧から `ImportCM`、`CharacterMgr` が消える |
| `fix: URP でギズモを描き、ウィンドウの上でゲームの入力を止める` | `ModelGizmoManager` の `endCameraRendering`。`WindowManager` のカメラ、`EventSystem`、カーソル。`WindowManager` の `GizmoRender` のロックと掴みの抑止を外し、`GizmoRenderHack` を消す (`WindowManager` が使うので、5 番目ではなくここで消す) | **ここでビルドが通る**。`dotnet test` が通る |
| `feat: 配置の Undo と Redo を自前の履歴で行う` | 積み場のクラス、`ModelPlacementHistory` の登録先、ボタンとキー (7 節の 3) | ビルド、テスト (積み場の単体テスト)。e の後に外した (7 節の 3) |
| `test: 実機の確認用の RuntimeChecks を足す` | `Census()` と、`SelfModelPlacer` を通した寿命のループ | ビルド |

### d. 実機で確かめる

`crc3d3-devbridge` の `restart-verify` スキルの手順で、ゲームを止めて配備し、起動して最新のセーブを読む。確かめるのは次のとおり。

1. BepInEx のログにプラグインの読み込みがあり、エラーと例外が無い。
2. Alt+I で開閉する。I がゲームに届かない。検索欄に打っている間、WASD でキャラが動かない。フィールドの移動中もウィンドウを押せる。
3. Mod の一覧の件数が、索引の `.menu` の件数から隠したものを引いた数と合う。アイコンが出る。2 回目の起動はキャッシュで早い。検索、タグ、フラットビュー、並べ替え、お気に入り、履歴が動く。
4. ダブルクリックと [配置] で、`SpawnPoint` の場所に置かれる。バリエーションのダブルクリックでそのバリエーションが置かれる。配置中の一覧とモデル操作ウィンドウに出る。
5. 試作の代表の 5 つ (`ck_水飲み器.menu`、`2206_bus_stop_i_.menu`、`accnip_awa2_i_.menu`、`SKB_maid_16_accKubiwa_i_.menu`、`kb-Hoshino_acchat_i_.menu`) で、プラグインのレンダラーに `Hidden/InternalErrorShader` が 0 件。スクリーンショットで不透明、半透明、カットアウト、アウトラインを見る。
6. ギズモがスクリーンショットに写る。掴んで動かせる。Z、X、C と表示対象が効く。ウィンドウの上ではカメラが動かない。
7. 数値の入力、XYZ連動、親メイド (メイドと主人公の頭) の追従、親モデル、レイヤー、表示の切り替え、削除、リセットが動く。アタッチした小物の `lossyScale` を控える (8 節の 2)。
8. プリセットの保存、読込、削除。保存した XML の中身。
9. 各操作が Undo 1 回で戻り、Redo 1 回で進む。e の後に Undo と Redo を外したので、今は確かめる項目ではない。
10. Mod の `.tex` を書き換えて [モデル再読込] を押すと反映される。
11. 全削除の次のフレームと、セーブを読み直した後に、`Census()` がすべて 0。シーン全体の Material と Texture2D の数が始める前に戻る。
12. 設定の追加フォルダー、アイテム更新、キャッシュを再構築、重複ファイルの出力が動く。

### e. 仕上げ

1. `/deslop` を実行してからコミットする。
2. 写したコードのコメントは経緯や理由を多く含み、このリポジトリのコメントの決まりに合わない。`/pstack:no-comments` で見直す。
3. README と `CLAUDE.md` の構成の表を、移植後の形に書き直す。

e で行ったこと:

| コミット | 中身 |
|---|---|
| `f529a2a` | 外した機能だけが使っていて呼び出し元の無くなったコード (空の `#if COM3D25`、ラッパーの使われないプロパティ、`AttachByBoneName`、一括操作、`RefMenuItem`、プリセットの `type` と `myRoomId`、`UpdateIcon` など) を消した |
| `7456bb3` | モデル操作ウィンドウのレイヤーの行 (7 節の 6) |
| `498dfe3` | 作り直した後の検索結果 (8 節の 13) は移植元と同じと書いた |
| `27079d8` | `/pstack:no-comments` でコメントを削った。コードのトークン列は変わっていない |
| `0e713b3` | README、THIRD-PARTY-NOTICES、`CLAUDE.md`。移植の途中だけに使った `tools/port/build-errors.ps1` などを消した |

e の後に行ったこと:

| コミット | 中身 |
|---|---|
| `212b1d1` | 配置の Undo と Redo を外した (7 節の 3)。結果は `docs/experiments/runtime-report.md` の「Undo と Redo を外した後の確認」 |

## 7. 決めてほしいこと

2026-12-10 時点では、どれも元に戻せるので推奨どおりに進める。ユーザーが変えたら、ここと該当のコミットを直す。

1. **公式の表示**。CRC に COM3D2 の公式アイテムは無い。CRC 自身のアセットは `.menu` ではなく Addressables のカタログにあり、置くには新しい読み込みを作る必要がある。推奨は、公式をカテゴリと設定から外すこと。
2. **追加の Mod フォルダーの見せ方**。推奨は、「Mod」の下に、追加のフォルダーごとにそのフォルダーの名前で 1 段のフォルダーを作ること。`<GameDir>\Mod` の中身は今と同じく「Mod」の直下に並べる。同じ相対パスのフォルダーが混ざらず、どのフォルダー由来かが見て分かる。c で実装した。追加のフォルダーの名前が `Mod` (例: `W:\COM3D2_5\Mod`) だと、パンくずは `Root \ Mod \ Mod \ …` になる (`docs/experiments/img/port-02-main-window.png`)。
3. **Undo と Redo の操作**。移植元は SceneEditor の画面とキーに任せていて、自前の操作が無い。c では、モデル操作ウィンドウのタブの行に [元に戻す][やり直す] を置き、ウィンドウを開いている間だけ Ctrl+Z と Ctrl+Y を効かせた。e の後にユーザーが Undo と Redo を持たないと決めたので、履歴 (`ModelPlacementHistory`、`ModelPlacementUndoStack`、`ReplacementTable`)、ボタン、キー、`KeyBindType.Undo` と `Redo` を消し、ウィンドウの最小と既定の幅を移植元の 380 に戻した。設定ファイルのキーの名前は文字列で読み、`KeyBindType` に無い名前は読み飛ばす。enum のままだと、`Undo` と `Redo` を書いた設定ファイルで `XmlSerializer` が例外を出し、起動時に既定の設定で上書きする (実機で、知らない名前の `<key>` で例外が出ることを確かめた)。
4. **置けない .menu の扱い**。`additem` の無い `.menu` (セット、色替え、削除用) と `mod_*.mod` は、モデルとして置けない。メイドのモードが無くなると、押しても何も起きない。推奨は、一覧に出さないこと。試作の一覧も同じ規則だった。
5. **親メイドの候補**。CRC の `allCharaList` にはメイドと男性 (主人公を含む) が混ざる。試作では主人公の頭へのアタッチを確かめた。推奨は、ボーンのあるキャラを全部候補に入れ、行の名前は「親メイド」のままにすること。
6. **モデル操作ウィンドウのレイヤーの行**。移植元の `ModelOperationWindow` は一覧より下に 7 行分 (`BOTTOM_ROW_COUNT`) を取るが、描く行は 8 つ (ギズモ、表示対象、位置、回転、拡縮、親メイド、親モデル、レイヤー) ある。このため最後のレイヤーの行は、ウィンドウをどの高さにしても見えない。d で、COM3D2.5 の移植元 v2.6.0.0 でも同じことを確かめた (`docs/experiments/img/port-11-source-model-operation.png`)。推奨どおり、e で `BOTTOM_ROW_COUNT` を 8 にしてレイヤーの行を出した (一覧が 1 行ぶん短くなる)。移植元の最小の高さ 340 は 7 行のときの値で、8 行では最小の高さでレイヤーの行が切れるので、最小の高さを行の数から求める式にした (354)。`docs/experiments/img/port-14-model-operation-layer-row.png` と `port-15-model-operation-min-height.png`。
7. **左のフォルダーのツリーの見た目**。移植元と違う見た目にした。ユーザーの指示で、試作 (ブランチ `prototype` の `GUITreeView`) の見た目に合わせた。行ごとのボタンの枠と `>` の画像をやめ、開閉は `+` と `-` の四角いボタン、名前は枠の無い文字にして、後ろに中のアイテムの数を `7968 (1,443)` のように付けた。字下げは 1 段 14 px (移植元は 10 px)。今のフォルダーは文字をアクセントの色 (水色) にする。試作も選んだフォルダーをこの色で示していた。数はタイルの数 (`GetFileCount(true)`) で、バリエーションをまとめたアイテムは 1 つと数える。試作は `.menu` の数を数えたので、同じフォルダーでも試作より少ない (7968 は試作が 2,077、移植版が 1,443)。文字列はツリーが変わる (`ModItemManager.treeVersion` が進む) までフォルダーごとに使い回す。ツリーの形、開閉、押して移る動き、パンくず、タイルの表示は移植元のまま。試作の画像 (`docs/experiments/img/ui-items.png`) でツリーの後ろが暗いのは、後ろにあったゲームの物 (枠のある暗い板) で、ツリーの背景ではない。画素で見ると、暗い面の左の縁はツリーの `-` のボタンの途中にあり、ツリーより下では暗くない。試作のコードも背景を描いていないので、背景は足していない。

## 8. リスク

1. **ビルドが c の途中まで通らない**。a から c の 6 番目まではビルドが赤いので、途中のコミットを二分探索に使えない。各コミットでエラーの一覧が減ることと、残りの名前が決まった集合に収まることを確かめて補う。
2. **アタッチで小物が歪む、キャラが消えると巻き添えになる**。移植元はラッパーをボーンの子にするので、ボーンの拡縮を受け継ぐ。CRC の頭のボーンの `lossyScale` は軸ごとに 0.93〜1.04 で、小物は最大 7% ほど歪む。場面の途中でキャラが消えると配置の GameObject も消える。移植元では Mesh と Material が全削除かシーンの切り替えまで残るので、c の 5 番目で `SelfModelPlacer.ReleaseDestroyedModels` を足した。ウィンドウを閉じている間も入口の `Update` から毎フレーム呼び、ラッパーが外から破棄された配置を削除して、`ModelInstance` の Mesh、Material、テクスチャを返す。ボーンの子にする作りは移植元のまま進め、d の 7 で確かめる。目に見える問題なら、試作の `PlacementManager` の追従 (ボーンの子にせず `LateUpdate` で位置と回転だけを合わせる) に替える。d で、いちばん歪む頭 (`lossyScale` 0.964、0.982、1.000) に付けたヘイローと付けないヘイローを並べて撮り、輪の幅は画面で同じ 167 px だった (`docs/experiments/img/port-05-attach-skew.png`)。目に見えないので移植元の作りのままにする。
3. **同じ名前の .menu の取り違え**。移植元は menu をファイル名で持ち、`GameUty` が選んだ 1 つを置く。コーパスでは 2,641 の名前が重複していた。CRC 版は `MenuInfo` にフルパスを持たせて、押したファイルを置く。プリセットには `fileName` に加えて `filePath` を書き、読むときはパスを先に試し、無ければ `ModFileIndex.Resolve(fileName, フォルダー)` で引く。足すのは要素だけなので、移植元の形式のプリセットも読める。
4. **置く位置の高さ**。`.menu` のメッシュは体の座標で作られている (チョーカーは根元の 1.4 m 上)。床のコライダーの無い部屋 (6F の自室) では `SpawnPoint` が注視点を返すので、チョーカーが頭の上に出る。試作は見た目の底を床に合わせて直したが、移植元に無い動きなので入れない。気になれば後で足す。
5. **アイコンのメモリ**。移植元の `TextureManager` は、見たアイコンをシーンの切り替えまで全部持つ。3 万件を超える Mod をフラットビューで眺めると、その分のテクスチャが残る。移植元と同じ動きなので変えない。
6. **解決できないテクスチャ**。COM3D2 本体の衣装テクスチャを参照する色替え Mod は、CRC に元が無い。`.mate` と `.model` の 9% (1,969 / 22,050) がこれに当たる (試作の実験 1)。警告を出してテクスチャ無しで描く。
7. **カテゴリで隠れる menu**。移植元は、`category` が編集できる部位でない menu を隠す (`FixMenu` の `isHidden`)。知らない部位の名前を使う小物の Mod は一覧に出ない。移植元と同じ動きなので変えない。
8. **CRC のタイトルのシーン名**。移植元は `"SceneTitle"` でプラグインを閉じる。CRC の名前が違えば、タイトルに戻ってもウィンドウが開いたままになる。c の 3 番目で確かめ、CRC も `SceneTitle` だった (実機の `SceneManager` のビルド設定は `_crc`、`SceneADV`、`SceneWorld`、`SceneTitle`、`SceneRomanceSystem` の 5 つ)。
9. **MTEUtils のコミットの差**。5.3 節のとおり。曖昧な呼び出しのエラーが出たら、サブモジュールを `6d52afa` に戻す。
10. **モデル再読込で .tex の変更が出ない**。移植元の `ReloadModel` は、新しい中身を読み終えてから古い中身と入れ替える (失敗したら古いものを残す)。`TextureStore` は解決したパスごとにテクスチャを共有するので、古い中身が持っている間に読むと、ファイルを読み直さずに同じテクスチャを返す。読み直すときは、その配置が使うパスを `TextureStore` で読み直させる手段を足す。試作は先に古い中身を片付けてから読んでいたが、それだと失敗したときに古いモデルが残らない。c の 5 番目で `ModelInstance.DetachTextures` (中で `TextureStore.Detach`) を足し、`ReloadModel` は読む前に古い中身のテクスチャを共有から外す。古い中身は外したテクスチャを使い続け、返したときに破棄される。新しい中身は同じパスをファイルから読み直す。CRC から借りたテクスチャは外さない。移植元の再読込は `.mate` か `.tex` が欠けていると失敗にして古いモデルを残したが、CRC 版の `ModelLoader` は警告を出して欠けたまま組み立てるので、その場合も入れ替わる。d の 10 で確かめる。
11. **作り直した配置を指す履歴**。Undo で配置を消して Redo で作り直すと、ラッパーが別のインスタンスになる。その配置を指していた後の項目 (移動、表示、レイヤー、アタッチ) は古いラッパーを指したままなので、Redo で適用できずに捨てられる。移植元の `ModelPlacementHistory` の作りで、SceneEditor の履歴でも同じ。`RuntimeChecks` の寿命のループは、配置と削除の Undo と Redo を、ほかの操作を積む前に確かめる。d の 9 で確かめ、問題なら作り直したラッパーを古いラッパーから引ける表を履歴に持たせる。d で「置く、動かす、Undo、Undo、Redo、Redo」が動かした位置に戻らないことを確かめ、表 (`ReplacementTable`) を足して直した。 e の後に Undo と Redo を外したので、この事象は無くなった。
12. **CRC が直接読む C のキー**。ギズモの拡縮の既定のキー C は、CRC の `NavigationWindowManager` (道案内の終了)、`MessengerManager` と `ARMessageWindowManager` (確認の「いいえ」) が `UnityEngine.Input.GetKeyDown(KeyCode.C)` で直接読む。`GameHotkeyGuard` がパッチする `InputManager` と `InputUtility` を通らないので、道案内の間にモデルのモードで C を押すか、検索欄に c を打つと道案内が終わる。Z と X (修飾キー無し) は、`SceneWorld` で使われていない (X はスクリーンショットで Shift か Alt と組み合わせたときだけ)。止めるには `UnityEngine.Input` そのものか呼び出し元の 3 つをパッチする必要があり、どちらも `HotkeyInputRule` の拡張では済まないので、手を入れていない。
13. **作り直した後の検索結果**。一覧を作り直す操作 (設定の「ModアイテムをMPN毎に表示する」、[キャッシュを再構築]、[設定をリセット]、追加の Mod フォルダーの [追加] と [削除]) の後、検索結果を開くと、作り直す前の検索結果のタイルが残り、フォルダーのタイルのアイコンが消える。`InitItemCache` は検索の文字列を空にし、`RemoveItemChildren(searchRootItem)` を呼ぶ。検索結果の `TempDirItem` は子の親を書き換えないので、`RemoveItem` は子を本来の親からは外すが検索結果からは外さず、フォルダーの子だけを空にする。続く `UpdateSearchItems` は文字列が空なので何もせず戻る。移植元の `481f99a` の `ModItemManager.cs` (`InitItemCache` 279〜293 行、`UpdateSearchItems` 2584〜2615 行の 2593 行の早期の戻り、`RemoveItem` 3206 行) と `ModItemBase.cs` (`TempDirItem` 451 行) が同じ作りで、移植元でも作り直す操作 (`ModItemWindow.cs` 1613、1620、1830、1840 行) の後に同じことが起きる。移植版で足したのは [追加] と [削除] の 2 つの入口だけなので、移植元と同じ動きとして手を入れていない。[アイテム更新] (作り直さない `Load()`) では起きないことを実機で確かめた (2026-12-10、「table」の 32 件と「水飲み」の 3 件が更新の後もアイコンを持つ)。
14. **同じ名前の .menu を消した後のバリエーション**。Mod フォルダーに `ck_水飲み器` の 8 ファイルを写して [アイテム更新] を押し、写したものを消してもう一度 [アイテム更新] を押すと、`ck_水飲み器_z1.menu` が元のアイテムのバリエーションに加えて単独のアイテムとしても一覧に残った。作り直す操作で直る。原因は調べていない (8 節の 3 で足したパスの比較か、移植元の `CollectVariationMenu` の作りか)。

## 9. 公式の小道具 (2026-12-10)

ユーザーの指示で、CRC 3D 3 公式の小道具 prefab 266 件を一覧から選んで置けるようにした。ステージと建物 182 件、衣装パーツ、NPC は対象外のまま。調査は `docs/experiments/official-objects-survey.md`、実機の確認は `docs/experiments/runtime-report.md` の「公式の小道具の確認」。

進め方は本体の移植と同じく、移植元の公式背景オブジェクトのコードを写し、MyRoom・Mod の nei・`.asset_bg` を削り、ゲームに依存する所だけを CRC 用に書き換えた。画面、操作、ツリーの形 (`公式 > 背景オブジェクト > <カテゴリ> > <名前>`) は移植元と同じ。

| 移植元 | 扱い |
|---|---|
| `BgObject/BgObjectInfo.cs` | 写した。`assetBundleName`・`neiFilePath`・`isOfficial`・`myRoomId`・`thumbnailFileName` を削り、`category`・`name`・`officialAssetName` だけにした |
| `BgObject/BgObjectItem.cs` | 写した。サムネイルはマイルームだけにあったので削り、いつも共通アイコンを返す |
| `BgObject/OfficialBgObjectLoader.cs` | 写した。`PrepareOnMainThread` で控えを作り、ワーカーは `LoadAll` だけを読む形は同じ。出どころを `PhotoBGObjectData` から `GameResource.AssetManager.locationMap.catalogs` のうち `catalogType == Bg` の `AssetBundleCatalog` (`bg`、`bg_2`) のキーに替えた。名前とカテゴリは新しい `OfficialBgObjectNames` (実機なしでテストできる純粋関数) に任せる |
| `ModItemManager` の `officialRootItem`、`LoadOfficialBgObjectItems`、`RegisterOfficialBgObjectItems`、`GetOrCreateBgObjectItem`、`CreateBgObjectModel`、`GetBgObjectInfo`、`GetModelBaseName`・`GetModelThum` の背景オブジェクトの分岐、`UpdateModelItem` の分岐、`GetOrCreateModelBgObjectItem` | 写した。マイルームと Mod の nei の分岐、`MTEUtils.ExecuteAfterMenuDataBaseReady` を削った。配置先のプラグインを選ぶ分岐 (`pluginName`) は CRC 版に無いので削った |
| `ModItemBase` の `ModItemType.BgObject`、`ModelBgObjectItem` | 写した |
| `ModItemWindow` の `canCreateSelectedModel` とフッターの `BgObjectItem` | 写した。`HandMenuItem` の条件は削った |
| `ModelPlacerManager.CreateOfficialBgObject` | 写した。作れなかったときに履歴へ積まないよう、作った配置を返す |
| `SelfModelPlacer.CreateGameModel`・`PrepareGamePrefabInstance`・`RegisterCreatedModel` の `keepPrefabTransform`・`RestoreModel` の種類の分岐、`ModelPlacementType`、プリセットの `type` | 写した。`ModelPlacementType` は `Mod` と `Prefab` だけにした。prefab の探し方 (`BgMgr.CreateAssetBundle`、`Resources.Load`、`.menu` への逃がし、`IsOfficialPhotoPrefabName`) を `GameResource.Instantiate<GameObject>(key, 自前の親, false, null)` に替えた |
| `PluginInfo.BgObjectIcon`・`BgObjectIconTexture`、`assets/icons/` | そのまま写した。`node_modules/` は `.gitignore` に足した |
| `OfficialObjectInfoWrapper` | 写したコードの `RegisterCreatedModel` が `infoWrapper` に使うので、名前を変えずに残す |

決めたこと:

1. **ツリーの「公式」**。7 節の 1 では公式をカテゴリから外したが、移植元のツリーの形に合わせて「公式」(`Official`) を戻し、その下は「背景オブジェクト」だけにした。
2. **小道具の見分け方**。Bg カタログのキーに `odogu` を含むものを小道具とする (266 件)。キーは空白を含むものがあり、そのまま配置名とプリセットの `fileName` に使う。`bg` と `bg_2` の重複は大小を無視して 1 件にする。
3. **表示名**。`CRC.Database.GachaponPrizesData` の `displayName` を `assetName` と大小を無視して突き合わせる。景品交換の行の一部は SD アクスタの `assetName` を使い回しているので、id 順で先の行を使う (例: `crc_Odogu_SDAcsta_Shitataka` は「ガンナーセット」ではなく「強か」)。無いものはキーから `crc_odogu_` か `odogu_` を外した名前にする。
4. **カテゴリ**。景品データにあるものはその `category`、無いものは接頭辞を外したキーの最初の語 (`_` か空白まで) を表 1 つで引き、無ければ「その他」。表は景品データのカテゴリ名と揃え、`sdacsta` と `capsuletoy` を「カプセルトイ」、`craneprize` と `cranegame` を「クレーン」にした。別の名前 (「SD アクスタ」「クレーン景品」) にすると、景品データにある箱入りフィギュアと無い箱無しフィギュアが別のフォルダーに分かれるため。照明は `streetlight`・`polelight`・`groundlight`・`spotlight`・`beam`。実機では 11 個のカテゴリに分かれた (その他 87、料理 49、カプセルトイ 31、飲み物 25、NEI 18、デザート 15、クレーン 14、照明 10、射的 8、ボウリング 5、ライブステージ 4)。
5. **置き方**。`BgManager.AddBgItem` は使わない。`SetBg` のたびに `ClearBgItem` で全部消えるため。`GameResource.Instantiate` は prefab を読み、複製し、すぐに prefab の参照を `Release` する。複製は参照を持たないので、片付けは `Object.Destroy` だけでよい (`BgManager` も追加物を `Object.Destroy` で消し、`GameBehaviour` が `Release` するのは `GameObject` 以外の読み込み物だけ)。prefab の Mesh と Material はゲームの物なので、`.menu` のように `ModelInstance` で破棄しない。描画は追加の手当て無しで正しく出る (`BgManager.AddBgItem` も `MaterialConverterURP` を通さない)。
6. **配置中の一覧での見分け方**。移植元は公式の配置を、一覧の情報が引けるか (`GetBgObjectInfo(fileName) != null`) で見分けた。CRC 版は配置を作るときに種類 (`Mod` か `Prefab`) を `OfficialObjectInfoWrapper.placementType` に持たせ、配置中の一覧とプリセットの保存はその値を使う。一覧を読む前にプリセットを読んでも配置中の一覧から落ちないようにするため。はじめは `fileName` に拡張子が無いかで推し量っていたが、キーの形に頼らず、作った経路そのものを記録する形にした。景品データの行は `OfficialBgObjectNames.CreateInfoList` の中で id 順に並べ、呼び出し側の並びに頼らない。
7. **サムネイル**。CRC の Bg カタログの prefab にサムネイルは無いので、移植元の共通アイコンを使う。
8. **選んだモデルの明滅**。移植元は `sharedMaterials` の `_Color` を書き換えて明滅させた。CRC の公式の小道具はマテリアルをゲーム側の物と共有するので、同じ prefab を使うゲームの物や、同じ小道具の別の配置まで一緒に色が変わる。明滅は `MaterialPropertyBlock` でマテリアルの枠ごとに上書きし、選択を外したら元から上書きの無かった枠は上書きを消す。Mod のモデルも同じ経路を通る。実機で、同じブーケを 2 つ置いて片方を選ぶと、選んだ方だけが緑になり、共有のマテリアルの `_Color` は `(1, 1, 1, 1)` のままだった。外すと上書きは残らなかった。水飲み器 (Mod) も明滅した。
