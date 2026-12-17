using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class SelfModelPlacer
    {
        public const string PluginName = "ModItemExplorer";

        private const string ParentObjectName = "ModItemExplorer Model Parent";

        internal const string CollisionObjectName = ObjectNames.Model + "Collision";

        private const int DefaultLayer = 0;

        private const int MaxLayer = 31;

        private const int FallbackCharactorLayer = 10;

        private const string CharactorLayerName = "Charactor";

        public const float GizmoScale = 0.5f;

        private static readonly Color SelectedHighlightColor = new Color(0.4f, 1f, 0.4f, 1f);

        private static readonly Color PreviewHighlightColor = new Color(1f, 0.1f, 0.1f, 1f);

        /// <summary>ハイライトの明滅周期(秒)</summary>
        private const float HighlightCycle = 1.2f;

        private static ModItemManager modItemManager => ModItemManager.instance;

        private static Config config => ConfigManager.instance.config;

        private static SelfModelPlacer _instance = null;
        public static SelfModelPlacer instance
            => _instance ?? (_instance = new SelfModelPlacer());

        private SelfModelPlacer()
        {
            ApplyGizmoTarget();
            ModelGizmoManager.instance.onGrabbed = OnGizmoGrabbed;
        }

        private void OnGizmoGrabbed(GameObject go)
        {
            var model = FindModelByGameObject(go);
            if (model == null)
            {
                return;
            }

            SetSelectedModel(model);
        }

        private readonly List<StudioModelStatWrapper> _models = new List<StudioModelStatWrapper>();

        private readonly Dictionary<StudioModelStatWrapper, GameObject> _modelContents
            = new Dictionary<StudioModelStatWrapper, GameObject>();

        public void FocusModel(StudioModelStatWrapper model)
        {
            var camera = FreeCameraManager.instance;
            if (!camera.isActive || model == null || !_modelContents.TryGetValue(model, out var content) || content == null)
            {
                return;
            }

            if (model.isDirectory) content = (GameObject)model.obj;
            Bounds? bounds = null;
            foreach (var renderer in content.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
                {
                    continue;
                }
                var combined = bounds ?? renderer.bounds;
                combined.Encapsulate(renderer.bounds);
                bounds = combined;
            }

            ClearPreview();
            SetSelectedModel(model);
            camera.Focus(bounds ?? new Bounds(content.transform.position, Vector3.one));
        }

        public bool CanReloadModel(StudioModelStatWrapper model)
        {
            GameObject content;
            return Owns(model) && model.obj is GameObject && (GameObject)model.obj != null
                && model.infoWrapper != null
                && string.Equals(Path.GetExtension(model.infoWrapper.fileName), MenuExtension, StringComparison.OrdinalIgnoreCase)
                && _modelContents.TryGetValue(model, out content) && content != null;
        }

        /// <summary>外側の配置オブジェクトを保ち、中身の読み込みに成功してから交換する。</summary>
        public bool ReloadModel(StudioModelStatWrapper model)
        {
            if (!CanReloadModel(model)) return false;

            var wrapper = (GameObject)model.obj;
            var oldContent = _modelContents[model];
            ModelInstance oldInstance;
            _disposables.TryGetValue(model, out oldInstance);
            ModelInstance replacement = null;
            List<(Collider, Renderer)> colliders;
            try
            {
                oldInstance?.DetachTextures();
                var result = ModelLoader.LoadFromMenu(model.infoWrapper.filePath, modItemManager.modFileIndex, textureStore);
                if (!result.Ok)
                    throw new InvalidOperationException(result.Error);

                replacement = result.Instance;
                var replacementGo = replacement.Root;
                replacementGo.SetActive(false);
                SetLayerRecursively(replacementGo, oldContent.layer);
                replacementGo.transform.SetParent(wrapper.transform, false);
                replacementGo.transform.localPosition = oldContent.transform.localPosition;
                replacementGo.transform.localRotation = oldContent.transform.localRotation;
                replacementGo.transform.localScale = oldContent.transform.localScale;
                colliders = AddColliders(replacementGo, enabled: model.collisionEnabled);
            }
            catch (Exception e)
            {
                replacement?.Dispose();
                MTEUtils.LogWarning("モデルの再読み込みに失敗しました。{0}", e.Message);
                MTEUtils.ShowDialog("モデルの再読み込みに失敗しました（元のモデルを保持）\n" + e.Message);
                return false;
            }

            EndHighlight();
            var wasActive = oldContent.activeSelf;
            oldContent.SetActive(false);
            oldContent.transform.SetParent(null, false);
            _modelContents[model] = replacement.Root;
            _disposables[model] = replacement;
            model.colliders = colliders;
            replacement.Root.SetActive(wasActive);
            UnityEngine.Object.Destroy(oldContent);
            oldInstance?.Dispose();
            RefreshHighlight();
            MTEUtils.Log("モデルを再読み込みしました。{0}", model.infoWrapper.fileName);
            return true;
        }

        // Mesh と Material は GameObject を Destroy しても解放されない
        private readonly Dictionary<StudioModelStatWrapper, ModelInstance> _disposables
            = new Dictionary<StudioModelStatWrapper, ModelInstance>();

        internal readonly TextureStore textureStore = new TextureStore();

        private GameObject _parentGo = null;

        private ModelPlacementHistory _history = null;

        public ModelPlacementHistory history
            => _history ?? (_history = new ModelPlacementHistory(this));

        public class AttachPoint
        {
            public string displayName;

            /// <summary>アタッチ先のボーン名。null は「なし」（ワールド配置）</summary>
            public string boneName;
        }

        public class AttachState
        {
            public string maidGuid;

            /// <summary>メイドのボーン名。モデルへのアタッチでは空</summary>
            public string boneName;

            /// <summary>アタッチ先モデルの名前 (StudioModelStatWrapper.name)。メイドへのアタッチでは null</summary>
            public string parentModelName;
        }

        public static readonly List<AttachPoint> AttachPoints = new List<AttachPoint>
        {
            new AttachPoint { displayName = "なし", boneName = null },
            new AttachPoint { displayName = "原点", boneName = "Bip01" },
            new AttachPoint { displayName = "頭", boneName = "Bip01 Head" },
            new AttachPoint { displayName = "首", boneName = "Bip01 Neck" },
            new AttachPoint { displayName = "胸", boneName = "Bip01 Spine1a" },
            new AttachPoint { displayName = "右胸", boneName = "Mune_R" },
            new AttachPoint { displayName = "左胸", boneName = "Mune_L" },
            new AttachPoint { displayName = "骨盤", boneName = "Bip01 Pelvis" },
            new AttachPoint { displayName = "左肩", boneName = "Bip01 L UpperArm" },
            new AttachPoint { displayName = "右肩", boneName = "Bip01 R UpperArm" },
            new AttachPoint { displayName = "左肘", boneName = "Bip01 L Forearm" },
            new AttachPoint { displayName = "右肘", boneName = "Bip01 R Forearm" },
            new AttachPoint { displayName = "左手", boneName = "Bip01 L Hand" },
            new AttachPoint { displayName = "右手", boneName = "Bip01 R Hand" },
            new AttachPoint { displayName = "左腿", boneName = "Bip01 L Thigh" },
            new AttachPoint { displayName = "右腿", boneName = "Bip01 R Thigh" },
            new AttachPoint { displayName = "左膝", boneName = "Bip01 L Calf" },
            new AttachPoint { displayName = "右膝", boneName = "Bip01 R Calf" },
            new AttachPoint { displayName = "左足", boneName = "Bip01 L Foot" },
            new AttachPoint { displayName = "右足", boneName = "Bip01 R Foot" },
        };

        private readonly Dictionary<StudioModelStatWrapper, AttachState> _attachStates
            = new Dictionary<StudioModelStatWrapper, AttachState>();

        /// <summary>
        /// Quaternion.eulerAngles は 0〜360 の解を 1 つ返すだけなので、±90 跨ぎや 360 周回で値が飛ぶ。
        /// 前の値に最も近い解を選び直して、表示と編集に使う連続なオイラー角を持つ
        /// </summary>
        private class RotationCache
        {
            public Quaternion rotation;
            public Vector3 eulerAngles;
        }

        private readonly Dictionary<StudioModelStatWrapper, RotationCache> _rotationCaches
            = new Dictionary<StudioModelStatWrapper, RotationCache>();

        private class HighlightTarget
        {
            public Renderer renderer;
            public int materialIndex;
            public Color originalColor;
            public bool hadPropertyBlock;
        }

        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        private readonly List<HighlightTarget> _highlightTargets = new List<HighlightTarget>();

        private Color _highlightColor;

        private readonly MaterialPropertyBlock _highlightBlock = new MaterialPropertyBlock();

        /// <summary>ギズモの操作種別。None はギズモ自体を隠す</summary>
        public enum GizmoDragType
        {
            None,
            Move,
            Rotate,
            Scale,
        }

        private GizmoDragType _dragType = GizmoDragType.Move;

        public GizmoDragType dragType
        {
            get => _dragType;
            set
            {
                if (_dragType == value)
                {
                    return;
                }

                _dragType = value;
                ApplyDragType();
            }
        }

        public GizmoTargetType gizmoTargetType
        {
            get => config.gizmoTargetType;
            set
            {
                if (config.gizmoTargetType == value)
                {
                    return;
                }

                config.gizmoTargetType = value;
                config.dirty = true;
                ApplyGizmoTarget();
            }
        }

        private void ApplyGizmoTarget()
        {
            var selectedOnly = gizmoTargetType == GizmoTargetType.Selected;
            ModelGizmoManager.instance.SetVisibleTarget(
                selectedOnly, selectedOnly ? selectedModel?.obj as GameObject : null);
        }

        private bool _useLocalSpace = true;

        /// <summary>true ならローカル軸</summary>
        public bool useLocalSpace
        {
            get => _useLocalSpace;
            set
            {
                if (_useLocalSpace == value)
                {
                    return;
                }

                _useLocalSpace = value;
                ModelGizmoManager.instance.SetUseLocalSpace(value);
            }
        }

        private StudioModelStatWrapper _selectedModel = null;

        /// <summary>操作対象として選択中のモデル。破棄済みなら null</summary>
        public StudioModelStatWrapper selectedModel
        {
            get
            {
                var go = _selectedModel?.obj as GameObject;
                if (go == null && _selectedModel != null)
                {
                    _selectedModel = null;
                    ApplyGizmoTarget();
                }
                return _selectedModel;
            }
            set => SetSelectedModel(value);
        }

        private void SetSelectedModel(StudioModelStatWrapper value)
        {
            if (value != null && !Owns(value))
            {
                return;
            }

            if (_selectedModel == value)
            {
                return;
            }

            _selectedModel = value;
            RefreshHighlight();
            ApplyGizmoTarget();
        }

        private bool _isModelEditMode = false;

        public bool isModelEditMode
        {
            get => _isModelEditMode;
            set
            {
                if (_isModelEditMode == value)
                {
                    return;
                }

                _isModelEditMode = value;
                if (!value)
                {
                    ClearPreview();
                }
                ApplyDragType();
                RefreshHighlight();
            }
        }

        private void BeginHighlight(GameObject content, Color color)
        {
            if (content == null)
            {
                return;
            }

            _highlightColor = color;
            // 公式の小道具のマテリアルはゲーム側の物と共有なので、色は Renderer ごとの上書きで変える
            foreach (var renderer in content.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null || !material.HasProperty(ColorPropertyId))
                    {
                        continue;
                    }

                    renderer.GetPropertyBlock(_highlightBlock, i);
                    _highlightTargets.Add(new HighlightTarget
                    {
                        renderer = renderer,
                        materialIndex = i,
                        originalColor = _highlightBlock.HasColor(ColorPropertyId)
                            ? _highlightBlock.GetColor(ColorPropertyId)
                            : material.GetColor(ColorPropertyId),
                        hadPropertyBlock = !_highlightBlock.isEmpty,
                    });
                }
            }
        }

        private void EndHighlight()
        {
            foreach (var target in _highlightTargets)
            {
                if (target.renderer == null)
                {
                    continue;
                }

                if (target.hadPropertyBlock)
                {
                    SetHighlightColor(target, target.originalColor);
                }
                else
                {
                    target.renderer.SetPropertyBlock(null, target.materialIndex);
                }
            }

            _highlightTargets.Clear();
        }

        private void SetHighlightColor(HighlightTarget target, Color color)
        {
            target.renderer.GetPropertyBlock(_highlightBlock, target.materialIndex);
            _highlightBlock.SetColor(ColorPropertyId, color);
            target.renderer.SetPropertyBlock(_highlightBlock, target.materialIndex);
        }

        public void RefreshHighlight()
        {
            EndHighlight();

            if (hasPreview)
            {
                BeginHighlight(_previewRoot, PreviewHighlightColor);
                return;
            }

            GameObject content;
            if (_isModelEditMode && config.modelSelectHighlight
                && selectedModel != null && _modelContents.TryGetValue(selectedModel, out content))
            {
                BeginHighlight(selectedModel.isDirectory ? (GameObject)selectedModel.obj : content, SelectedHighlightColor);
            }
        }

        private void UpdateHighlight()
        {
            if (_highlightTargets.Count == 0)
            {
                return;
            }

            var t = (Mathf.Sin(Time.time * Mathf.PI * 2f / HighlightCycle) + 1f) * 0.5f;

            foreach (var target in _highlightTargets)
            {
                if (target.renderer == null)
                {
                    continue;
                }

                var color = Color.Lerp(target.originalColor, _highlightColor, t);
                color.a = target.originalColor.a;
                SetHighlightColor(target, color);
            }
        }

        /// <summary>管理外なら null</summary>
        public StudioModelStatWrapper FindModelByGameObject(GameObject go)
        {
            if (go == null)
            {
                return null;
            }

            foreach (var model in _models)
            {
                if ((model.obj as GameObject) == go)
                {
                    return model;
                }
            }
            return null;
        }

        /// <summary>配置中のモデルのコピー</summary>
        public List<StudioModelStatWrapper> modelList
            => new List<StudioModelStatWrapper>(_models);

        public int modelCount => _models.Count;

        internal List<(StudioModelStatWrapper model, int depth, int parentIndex, bool hasChildren)> GetModelRows(
            ISet<StudioModelStatWrapper> collapsed)
            => ModelHierarchy.Rows(_models.OrderByDescending(model => model.isDirectory), GetParentModel, collapsed: collapsed);

        internal bool HasChildren(StudioModelStatWrapper model)
            => model != null && _models.Exists(child => GetAttachState(child)?.parentModelName == model.name);

        internal ModelTemplate BuildTemplate(StudioModelStatWrapper root)
        {
            var template = new ModelTemplate();
            foreach (var (model, _, parentIndex, _) in ModelHierarchy.Rows(_models, GetParentModel, root))
            {
                var item = BuildPresetItem(model);
                item.attachModelName = item.attachBoneName = item.attachMaidGuid = null;
                if (model == root)
                {
                    var t = ((GameObject)model.obj).transform;
                    var rotation = t.eulerAngles;
                    var scale = t.lossyScale;
                    item.posX = item.posY = item.posZ = 0;
                    item.rotX = rotation.x; item.rotY = rotation.y; item.rotZ = rotation.z;
                    item.sclX = scale.x; item.sclY = scale.y; item.sclZ = scale.z;
                }
                template.parts.Add(new ModelTemplate.Part { parentIndex = parentIndex, model = item });
            }
            return template;
        }

        private class LoadedModel
        {
            public GameObject content;
            public ModelInstance instance;
            public string fileName;
            public string filePath;
            public string placementType;
            public string directoryName;
            public HashSet<Renderer> skyParts;

            public void Discard()
            {
                instance?.Dispose();
                if (content != null)
                {
                    UnityEngine.Object.Destroy(content);
                }
            }
        }

        /// <summary>失敗したら null。group は希望の番号で、使用中なら空いている番号に変える</summary>
        public StudioModelStatWrapper CreateModel(string fileName, string filePath, int group, bool visible)
        {
            return Register(LoadModModel(fileName, filePath), group, visible, SpawnPoint.Default());
        }

        public StudioModelStatWrapper CreateGameModel(string assetName, int group, bool visible)
        {
            return Register(LoadGameModel(assetName), group, visible, SpawnPoint.Default());
        }

        private static LoadedModel LoadDirectory(string name) => new LoadedModel
        {
            content = new GameObject("Directory"),
            fileName = "__MIE_Directory__",
            placementType = ModelPlacementType.Directory,
            directoryName = string.IsNullOrWhiteSpace(name) ? "ディレクトリ" : name.Trim(),
        };

        public StudioModelStatWrapper CreateDirectory(string name, StudioModelStatWrapper parent = null)
        {
            if (string.IsNullOrWhiteSpace(name) || (parent != null && !_models.Contains(parent))) return null;
            StudioModelStatWrapper directory = null;
            history.RunSuppressed(() =>
            {
                directory = Register(LoadDirectory(name), 0, true, SpawnPoint.Default());
                if (directory == null || parent == null) return;
                if (!AttachToModel(directory, parent, ""))
                {
                    DeleteModel(directory);
                    directory = null;
                    return;
                }
                var t = ((GameObject)directory.obj).transform;
                t.localPosition = Vector3.zero;
                SetEulerAngles(directory, Vector3.zero);
                t.localScale = Vector3.one;
            });
            if (directory != null) history.RegisterPlacement(new[] { directory });
            return directory;
        }

        public bool RenameDirectory(StudioModelStatWrapper directory, string name)
        {
            if (directory?.isDirectory != true || !_models.Contains(directory) || string.IsNullOrWhiteSpace(name)) return false;
            name = name.Trim();
            if (directory.displayName == name) return true;
            var before = directory.displayName;
            directory.displayName = name;
            history.RegisterRename(directory, before, name);
            return true;
        }

        private LoadedModel LoadModModel(string fileName, string filePath)
        {
            ModelInstance instance = null;
            try
            {
                var result = ModelLoader.LoadFromMenu(filePath, modItemManager.modFileIndex, textureStore);
                if (!result.Ok)
                {
                    MTEUtils.LogWarning("モデルの読み込みに失敗しました。{0}", result.Error);
                    return null;
                }

                instance = result.Instance;
                SetLayerRecursively(instance.Root, GetModelLayer());
                return new LoadedModel
                {
                    content = instance.Root,
                    instance = instance,
                    fileName = fileName,
                    filePath = filePath,
                    placementType = ModelPlacementType.Mod,
                };
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("モデルの読み込みに失敗しました。{0}", fileName);
                MTEUtils.LogException(e);
                instance?.Dispose();
                return null;
            }
        }

        private LoadedModel LoadGameModel(string assetName)
        {
            GameObject modelGo = null;
            ModelInstance instance = null;
            try
            {
                if (assetName.EndsWith(ModBgObjectCatalog.Extension, StringComparison.OrdinalIgnoreCase))
                {
                    instance = AssetBgLoader.Load(assetName, modItemManager.GetBgObjectInfo(assetName)?.bundlePath);
                    modelGo = instance.Root;
                }
                else if (assetName.StartsWith(ComPrefabCatalog.Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    instance = ComPrefabLoader.Load(assetName, modItemManager.GetBgObjectInfo(assetName)?.cachePath);
                    modelGo = instance.Root;
                }
                else
                {
                    modelGo = GameResource.Instantiate<GameObject>(assetName, GetOrCreateParent().transform, false, null);
                }
                if (modelGo == null)
                {
                    MTEUtils.LogWarning("公式の小道具が見つかりません。{0}", assetName);
                    return null;
                }

                modelGo.name = assetName;
                SetLayerRecursively(modelGo, GetModelLayer());
                return new LoadedModel
                {
                    skyParts = PrepareGamePrefabInstance(modelGo),
                    content = modelGo,
                    instance = instance,
                    fileName = assetName,
                    placementType = ModelPlacementType.Prefab,
                };
            }
            catch (Exception e)
            {
                instance?.Dispose();
                MTEUtils.LogWarning("プレハブの読み込みに失敗しました。{0}", assetName);
                MTEUtils.LogException(e);
                if (modelGo != null)
                {
                    UnityEngine.Object.Destroy(modelGo);
                }
                return null;
            }
        }

        private StudioModelStatWrapper Register(LoadedModel loaded, int group, bool visible, Vector3 position, Quaternion? rotation = null, float scale = 1f)
        {
            if (loaded == null)
            {
                return null;
            }

            try
            {
                return RegisterCreatedModel(loaded, group, visible, position, rotation ?? Quaternion.identity, scale);
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("モデルの配置に失敗しました。{0}", loaded.fileName);
                MTEUtils.LogException(e);
                loaded.Discard();
                return null;
            }
        }

        private readonly List<LoadedModel> _preview = new List<LoadedModel>();
        private ModelTemplate _previewTemplate;

        private GameObject _previewRoot = null;

        private readonly PreviewView _previewView = new PreviewView();
        private BoxCollider _previewBox;
        private bool _canPlace;

        public bool hasPreview => _preview.Count > 0;
        internal float initialScale { get; set; } = 1f;
        internal float initialYaw { get; set; }

        /// <summary>仮配置を出す。同じモデルを仮配置中なら何もしない</summary>
        public void ShowModPreview(string fileName, string filePath)
        {
            if (IsPreviewing(fileName, filePath))
            {
                return;
            }
            SetPreview(LoadModModel(fileName, filePath));
        }

        public void ShowGamePreview(string assetName)
        {
            if (IsPreviewing(assetName, null))
            {
                return;
            }
            SetPreview(LoadGameModel(assetName));
        }

        private bool IsPreviewing(string fileName, string filePath)
        {
            return hasPreview && _previewTemplate == null && _previewRoot != null
                && _preview[0].fileName == fileName && _preview[0].filePath == filePath;
        }

        private void SetPreview(LoadedModel loaded)
        {
            if (loaded == null)
            {
                ClearPreview();
                return;
            }

            DiscardPreviewContent();
            _preview.Add(loaded);
            _previewRoot = new GameObject(ParentObjectName + " Preview");
            SetLayerRecursively(loaded.content, PreviewView.Layer);
            PlaceContent(loaded, _previewRoot, true);
            StartPreview();
        }

        internal void CaptureTemplateThumbnail(ModelTemplateItem item, StudioModelStatWrapper root)
        {
            EndHighlight();
            try
            {
                TextureManager.instance.modelThumbnails.CaptureTemplate(item, (GameObject)root.obj);
            }
            finally
            {
                RefreshHighlight();
            }
        }

        internal void ShowTemplatePreview(ModelTemplateItem templateItem)
        {
            var template = templateItem.template;
            if (_previewTemplate == template && _previewRoot != null) return;
            ClearPreview();
            _previewTemplate = template;
            _previewRoot = new GameObject(ParentObjectName + " Preview");
            var parents = new List<Transform>();
            try
            {
                foreach (var part in template.parts)
                {
                    var item = part.model;
                    var loaded = LoadPresetModel(item);
                    if (loaded == null)
                    {
                        ClearPreview();
                        DialogPopupWindow.ShowDialog("テンプレートのモデルを読み込めません。\n" + item.fileName);
                        return;
                    }
                    _preview.Add(loaded);
                    var node = new GameObject(item.fileName);
                    node.transform.SetParent(part.parentIndex < 0 ? _previewRoot.transform : parents[part.parentIndex], false);
                    node.transform.localPosition = new Vector3(item.posX, item.posY, item.posZ);
                    node.transform.localEulerAngles = new Vector3(item.rotX, item.rotY, item.rotZ);
                    node.transform.localScale = new Vector3(item.sclX, item.sclY, item.sclZ);
                    node.SetActive(item.visible);
                    parents.Add(node.transform);
                    SetLayerRecursively(loaded.content, PreviewView.Layer);
                    PlaceContent(loaded, node, item.visible);
                }
                TextureManager.instance.modelThumbnails.CaptureTemplate(templateItem, _previewRoot);
                StartPreview();
            }
            catch (Exception e)
            {
                ClearPreview();
                MTEUtils.LogException(e);
            }
        }

        private void StartPreview()
        {
            _previewBox = SpawnPoint.CreateBox(_previewRoot);
            UpdatePreviewPose();
            _previewView.Begin();
            RefreshHighlight();
        }

        private void UpdatePreviewPose()
        {
            var root = _previewRoot.transform;
            root.rotation = Quaternion.Euler(0f, initialYaw, 0f);
            root.localScale = Vector3.one * initialScale;
            root.position = SpawnPoint.Target(_previewView.distance, out var hit);
            _canPlace = !config.modelSnap || _previewBox == null || SpawnPoint.TryFit(_previewBox, hit);
        }

        /// <summary>仮配置をその場で本配置にする。仮配置が無ければ null</summary>
        public StudioModelStatWrapper CommitPreview(int group, bool visible)
        {
            if (!hasPreview || _previewRoot == null)
            {
                ClearPreview();
                return null;
            }

            var preview = _previewRoot.transform;
            if (!_canPlace)
            {
                DialogPopupWindow.ShowDialog("周囲にモデルが収まりません。配置位置や倍率を変えてください。");
                return null;
            }
            _previewView.End();
            EndHighlight();
            void PlaceParts(List<StudioModelStatWrapper> created)
            {
                for (var i = 0; i < _preview.Count; i++)
                {
                    var loaded = _preview[i];
                    var part = _previewTemplate?.parts[i];
                    var item = part?.model;
                    SetLayerRecursively(loaded.content, GetModelLayer());
                    _preview[i] = null;
                    var model = Register(loaded, item?.group ?? group, item?.visible ?? visible,
                        preview.position, preview.rotation, initialScale);
                    if (model == null) throw new InvalidOperationException("モデルを配置できません。");
                    created.Add(model);
                    if (item == null) continue;

                    if (part.parentIndex >= 0 && !AttachToModel(model, created[part.parentIndex], ""))
                    {
                        throw new InvalidOperationException("親モデルに接続できません。");
                    }
                    ApplyModelSettings(model, item);
                    if (i == 0)
                    {
                        var t = ((GameObject)model.obj).transform;
                        t.SetPositionAndRotation(preview.position, preview.rotation * t.localRotation);
                        t.localScale *= initialScale;
                    }
                }
            }

            try
            {
                return PlaceGroup(PlaceParts);
            }
            finally
            {
                DiscardPreviewContent();
            }
        }

        public StudioModelStatWrapper CopyModel(StudioModelStatWrapper root)
        {
            if (!_models.Contains(root)) return null;
            return PlaceGroup(created =>
            {
                foreach (var (model, _, parentIndex, _) in ModelHierarchy.Rows(_models, GetParentModel, root))
                {
                    var item = BuildPresetItem(model);
                    if (item == null) throw new InvalidOperationException("コピー元が見つかりません。");
                    if (parentIndex >= 0) item.attachModelName = created[parentIndex].name;
                    var copy = RestoreModel(item);
                    if (copy == null) throw new InvalidOperationException($"コピーできません。{model.displayName}");
                    created.Add(copy);
                }
            });
        }

        private StudioModelStatWrapper PlaceGroup(Action<List<StudioModelStatWrapper>> place)
        {
            var previous = selectedModel;
            var created = new List<StudioModelStatWrapper>();
            try
            {
                history.RunSuppressed(() => place(created));
                history.RegisterPlacement(created);
                selectedModel = created[0];
                return selectedModel;
            }
            catch (Exception e)
            {
                history.RunSuppressed(() =>
                {
                    for (var i = created.Count - 1; i >= 0; i--) ReleaseModel(created[i]);
                });
                selectedModel = previous;
                MTEUtils.LogException(e);
                return null;
            }
        }

        public void ClearPreview()
        {
            _previewView.End();
            DiscardPreviewContent();
        }

        private void DiscardPreviewContent()
        {
            if (!hasPreview && _previewRoot == null)
            {
                return;
            }

            EndHighlight();
            foreach (var loaded in _preview) loaded?.Discard();
            _preview.Clear();
            _previewTemplate = null;
            if (_previewRoot != null)
            {
                UnityEngine.Object.Destroy(_previewRoot);
            }
            _previewRoot = null;
            _previewBox = null;
            RefreshHighlight();
        }

        private void UpdatePreview()
        {
            if (!hasPreview)
            {
                return;
            }

            // シーンの切り替えで外から破棄される
            if (_previewRoot == null || _preview.Exists(loaded => loaded.content == null))
            {
                ClearPreview();
                return;
            }

            _previewView.Update();
            UpdatePreviewPose();
        }

        private static void PlaceContent(LoadedModel loaded, GameObject parent, bool visible)
        {
            var t = loaded.content.transform;
            t.SetParent(parent.transform, false);
            if (loaded.placementType != ModelPlacementType.Prefab)
            {
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;
            }

            if (!visible || loaded.placementType == ModelPlacementType.Directory) return;
            if (loaded.placementType == ModelPlacementType.Mod && !string.IsNullOrEmpty(modItemManager.GetMenu(loaded.fileName)?.iconName)) return;
            TextureManager.instance.modelThumbnails.CaptureOnce(loaded.fileName, loaded.content);
        }

        private static HashSet<Renderer> PrepareGamePrefabInstance(GameObject modelGo)
        {
            HashSet<Renderer> skyParts = null;
            var isBackground = modelGo.name.StartsWith(ComPrefabCatalog.Prefix + "bg_", StringComparison.OrdinalIgnoreCase);
            foreach (var renderer in modelGo.GetComponentsInChildren<Renderer>())
            {
                if (isBackground && ComPrefabCatalog.IsSkyPart(renderer.name))
                {
                    skyParts ??= new HashSet<Renderer>();
                    skyParts.Add(renderer);
                    renderer.enabled = false;
                }
                if (renderer != null && renderer.gameObject.name.Contains("castshadow"))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            foreach (var collider in modelGo.GetComponentsInChildren<Collider>())
            {
                if (collider != null)
                {
                    collider.enabled = false;
                }
            }
            foreach (var particle in modelGo.GetComponentsInChildren<ParticleSystem>())
            {
                if (particle != null)
                {
                    var main = particle.main;
                    main.loop = true;
                }
            }
            return skyParts;
        }

        private StudioModelStatWrapper RegisterCreatedModel(LoadedModel loaded, int group, bool visible, Vector3 position, Quaternion rotation, float scale)
        {
            var fileName = loaded.fileName;
            var resolvedGroup = ResolveGroup(fileName, group);
            var modelName = GetModelName(fileName, resolvedGroup);
            var wrapperGo = new GameObject(modelName);
            var modelGo = loaded.content;
            var instance = loaded.instance;

            try
            {
                wrapperGo.transform.SetParent(GetOrCreateParent().transform, false);
                PlaceContent(loaded, wrapperGo, visible);
                wrapperGo.transform.SetPositionAndRotation(position, rotation);
                wrapperGo.transform.localScale = Vector3.one * scale;

                AddGizmo(wrapperGo);
                wrapperGo.SetActive(visible);

                var wrapper = new StudioModelStatWrapper
                {
                    group = resolvedGroup,
                    name = modelName,
                    displayName = loaded.directoryName ?? modelName,
                    obj = wrapperGo,
                    pluginName = PluginName,
                    visible = visible,
                    hasSky = loaded.skyParts != null,
                    colliders = AddColliders(modelGo, loaded.skyParts),
                    infoWrapper = new OfficialObjectInfoWrapper
                    {
                        fileName = fileName,
                        filePath = loaded.filePath,
                        placementType = loaded.placementType,
                    },
                };

                _models.Add(wrapper);
                if (instance != null)
                {
                    _disposables[wrapper] = instance;
                }
                _modelContents[wrapper] = modelGo;

                selectedModel = wrapper;

                history.RegisterPlacement(new[] { wrapper });

                return wrapper;
            }
            catch
            {
                UnityEngine.Object.Destroy(wrapperGo);
                throw;
            }
        }

        private static List<(Collider, Renderer)> AddColliders(GameObject content, HashSet<Renderer> skyParts = null, bool enabled = true)
        {
            var colliders = new List<(Collider, Renderer)>();
            var layer = LayerMask.NameToLayer("BackGround");
            foreach (var renderer in content.GetComponentsInChildren<Renderer>(true))
            {
                var isSky = skyParts?.Contains(renderer) == true;
                if ((!renderer.enabled && !isSky) || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    continue;

                var mesh = renderer is SkinnedMeshRenderer skinned
                    ? skinned.sharedMesh
                    : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0)
                    continue;

                // 床判定用のレイヤーを描画レイヤーから独立させる。
                var collision = new GameObject(CollisionObjectName) { layer = layer };
                collision.transform.SetParent(renderer.transform, false);
                var collider = collision.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.enabled = enabled && !isSky;
                colliders.Add((collider, isSky ? renderer : null));
            }
            return colliders;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                if (child.name == CollisionObjectName)
                    continue;
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        /// <summary>毎フレーム呼ぶ</summary>
        public void Update()
        {
            UpdateGizmoKeyInput();
            ModelGizmoManager.instance.Update();

            foreach (var model in _models)
            {
                var go = model.obj as GameObject;
                if (go == null)
                {
                    continue;
                }

                var t = go.transform;
                var cache = GetOrCreateRotationCache(model, t);

                // Quaternion の == は近似比較
                if (t.localRotation == cache.rotation)
                {
                    continue;
                }

                cache.eulerAngles = ContinuousEuler(t.localRotation, cache.eulerAngles);
                cache.rotation = t.localRotation;
            }

            UpdatePreview();
            history.UpdateTransformAggregation(_models, isModelEditMode);

            UpdateHighlight();
        }

        /// <summary>連続なオイラー角。表示と編集はこれを使う</summary>
        public Vector3 GetEulerAngles(StudioModelStatWrapper model)
        {
            var go = model?.obj as GameObject;
            if (go == null)
            {
                return Vector3.zero;
            }
            return GetOrCreateRotationCache(model, go.transform).eulerAngles;
        }

        public void SetEulerAngles(StudioModelStatWrapper model, Vector3 eulerAngles)
        {
            var go = model?.obj as GameObject;
            if (go == null)
            {
                return;
            }

            var cache = GetOrCreateRotationCache(model, go.transform);
            cache.eulerAngles = eulerAngles;
            cache.rotation = Quaternion.Euler(eulerAngles);
            go.transform.localRotation = cache.rotation;
        }

        private RotationCache GetOrCreateRotationCache(StudioModelStatWrapper model, Transform t)
        {
            RotationCache cache;
            if (!_rotationCaches.TryGetValue(model, out cache))
            {
                cache = new RotationCache
                {
                    rotation = t.localRotation,
                    eulerAngles = t.localEulerAngles,
                };
                _rotationCaches[model] = cache;
            }
            return cache;
        }

        private static Vector3 ContinuousEuler(Quaternion rotation, Vector3 prev)
        {
            var euler = rotation.eulerAngles;
            // Unity の回転順 Z→X→Y では (180-x, y+180, z+180) も同じ回転を表す
            var mirrored = new Vector3(180f - euler.x, euler.y + 180f, euler.z + 180f);

            var nearestEuler = NearestEuler(euler, prev);
            var nearestMirrored = NearestEuler(mirrored, prev);
            return (nearestEuler - prev).sqrMagnitude <= (nearestMirrored - prev).sqrMagnitude
                ? nearestEuler
                : nearestMirrored;
        }

        private static Vector3 NearestEuler(Vector3 euler, Vector3 prev)
        {
            return new Vector3(
                prev.x + Mathf.DeltaAngle(prev.x, euler.x),
                prev.y + Mathf.DeltaAngle(prev.y, euler.y),
                prev.z + Mathf.DeltaAngle(prev.z, euler.z));
        }

        /// <summary>未アタッチなら null</summary>
        public AttachState GetAttachState(StudioModelStatWrapper model)
        {
            AttachState state;
            return model != null && _attachStates.TryGetValue(model, out state) ? state : null;
        }

        /// <summary>AttachPoints の番号。未アタッチや該当なしは 0</summary>
        public int GetAttachPointIndex(StudioModelStatWrapper model)
        {
            var state = GetAttachState(model);
            if (state == null || state.parentModelName != null)
            {
                return 0;
            }
            return Mathf.Max(0, AttachPoints.FindIndex(p => p.boneName == state.boneName));
        }

        /// <summary>メイドの部位へ付いていればそのメイド。モデルへのアタッチ中・未アタッチ・メイド不在は null</summary>
        public Maid GetAttachedMaid(StudioModelStatWrapper model)
        {
            var state = GetAttachState(model);
            if (state == null || state.parentModelName != null || string.IsNullOrEmpty(state.maidGuid))
            {
                return null;
            }
            return MTEUtils.GetMaidByGuid(state.maidGuid);
        }

        public void AttachFromUI(StudioModelStatWrapper model, Maid maid, AttachPoint point)
        {
            Attach(model, maid, point);
        }

        /// <summary>
        /// モデルをメイドのボーンにアタッチする。point.boneName が null ならワールドに戻す。
        /// 切替時はローカル位置・回転をリセットしてボーン直上に置く。
        /// ただしモデルへのアタッチから外してワールドへ戻すときは、ワールド姿勢を保つ
        /// </summary>
        public void Attach(StudioModelStatWrapper model, Maid maid, AttachPoint point)
        {
            if (!Owns(model))
            {
                return;
            }

            var go = model.obj as GameObject;
            if (go == null)
            {
                return;
            }

            var historyState = history.TryCaptureState(model);

            var keepWorld = GetParentModel(model) != null;

            Transform parent;
            if (point != null && point.boneName != null)
            {
                var bone = maid != null ? maid.body0.GetBone(point.boneName) : null;
                if (bone == null)
                {
                    MTEUtils.LogWarning("アタッチ先ボーンが見つかりません。{0}", point.boneName);
                    return;
                }

                parent = bone;
                keepWorld = false;
                _attachStates[model] = new AttachState
                {
                    maidGuid = maid.status.guid,
                    boneName = point.boneName,
                };
            }
            else
            {
                parent = GetOrCreateParent().transform;
                _attachStates.Remove(model);
            }

            if (keepWorld)
            {
                ReparentKeepingWorld(model, go, parent);
            }
            else
            {
                ReparentAndReset(model, go, parent);
            }

            history.RegisterAttach(model, historyState);
        }

        public StudioModelStatWrapper FindModelByName(string name)
        {
            return string.IsNullOrEmpty(name) ? null : _models.Find(m => m.name == name);
        }

        /// <summary>アタッチ先のモデル。モデルへアタッチしていなければ null</summary>
        public StudioModelStatWrapper GetParentModel(StudioModelStatWrapper model)
        {
            var state = GetAttachState(model);
            return state != null ? FindModelByName(state.parentModelName) : null;
        }

        private const int MaxAttachDepth = 64;

        /// <summary>model を parent へ付けられるか。自分自身・自分の子孫・管理外のモデルは不可</summary>
        public bool CanAttachToModel(StudioModelStatWrapper model, StudioModelStatWrapper parent)
        {
            if (!Owns(model) || !Owns(parent) || model == parent || !(parent.obj is GameObject))
            {
                return false;
            }

            var current = parent;
            for (var depth = 0; depth < MaxAttachDepth && current != null; depth++)
            {
                if (current == model)
                {
                    return false;
                }
                current = GetParentModel(current);
            }
            return current == null;
        }

        public void AttachToModelFromUI(StudioModelStatWrapper model, StudioModelStatWrapper parent)
        {
            AttachToModel(model, parent, "");
        }

        /// <summary>
        /// ワールド位置・回転・見た目の拡縮を保って別のモデルへ付け替える。boneName は空だけに対応する。
        /// 付けられなければ何もせず false
        /// </summary>
        public bool AttachToModel(StudioModelStatWrapper model, StudioModelStatWrapper parent, string boneName)
        {
            var go = Owns(model) ? model.obj as GameObject : null;
            if (go == null)
            {
                return false;
            }

            if (!CanAttachToModel(model, parent))
            {
                MTEUtils.LogWarning("このモデルにはアタッチできません。{0} → {1}",
                    model.displayName, parent != null ? parent.displayName : "(なし)");
                return false;
            }

            if (!string.IsNullOrEmpty(boneName))
            {
                MTEUtils.LogWarning("モデル内のボーンへのアタッチには未対応のため、原点へ付けます。{0}", boneName);
            }

            var historyState = history.TryCaptureState(model);
            _attachStates[model] = new AttachState { parentModelName = parent.name, boneName = "" };
            ReparentKeepingWorld(model, go, ((GameObject)parent.obj).transform);

            history.RegisterAttach(model, historyState);
            return true;
        }

        private void ReparentAndReset(StudioModelStatWrapper model, GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            SetEulerAngles(model, Vector3.zero);
        }

        private void ReparentKeepingWorld(StudioModelStatWrapper model, GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, true);
            _rotationCaches.Remove(model);
        }

        private static AttachPoint FindOrCreateAttachPoint(string boneName)
        {
            return AttachPoints.Find(p => p.boneName == boneName)
                ?? new AttachPoint { displayName = boneName, boneName = boneName };
        }

        /// <summary>アタッチ先モデルがまだ無ければワールド配置に戻して false</summary>
        internal bool RestoreAttachState(StudioModelStatWrapper model, ModelPlacementPresetItem item)
        {
            if (!string.IsNullOrEmpty(item.attachModelName))
            {
                var parent = FindModelByName(item.attachModelName);
                if (parent == null)
                {
                    Attach(model, null, null);
                    return false;
                }
                if (!AttachToModel(model, parent, item.attachBoneName))
                {
                    Attach(model, null, null);
                }
                return true;
            }

            if (string.IsNullOrEmpty(item.attachMaidGuid) || string.IsNullOrEmpty(item.attachBoneName))
            {
                Attach(model, null, null);
                return true;
            }

            var maid = FindAttachTargetMaid(item.attachMaidGuid);
            var point = FindOrCreateAttachPoint(item.attachBoneName);
            if (maid == null)
            {
                MTEUtils.LogWarning("アタッチ先が見つからないためワールド配置に戻します。{0}", item.attachBoneName);
                Attach(model, null, null);
                return true;
            }

            Attach(model, maid, point);
            return true;
        }

        private static Maid FindAttachTargetMaid(string maidGuid)
        {
            var maid = MTEUtils.GetMaidByGuid(maidGuid);
            if (maid != null)
            {
                return maid;
            }

            var maids = MTEUtils.GetReadyMaidList();
            var firstMaid = maids.Count > 0 ? maids[0] : null;
            if (firstMaid != null)
            {
                MTEUtils.LogWarning("アタッチ先メイドが見つからないため一覧の先頭のキャラに割り当てます。{0}", maidGuid);
            }

            return firstMaid;
        }

        public bool Owns(StudioModelStatWrapper model)
        {
            return model != null && model.pluginName == PluginName;
        }

        public void SetVisible(StudioModelStatWrapper model, bool visible)
        {
            if (!Owns(model))
            {
                return;
            }

            if (model.visible == visible)
            {
                return;
            }

            var historyState = history.TryCaptureState(model);

            model.visible = visible;

            var go = model.obj as GameObject;
            if (go != null)
            {
                go.SetActive(visible);
            }

            history.RegisterVisible(model, historyState, visible);
        }

        public void DeleteModel(StudioModelStatWrapper model)
        {
            if (!Owns(model))
            {
                return;
            }

            var models = ModelHierarchy.Rows(_models, GetParentModel, model).ConvertAll(row => row.model);
            history.RegisterPlacement(models, deleting: true);
            for (var i = models.Count - 1; i >= 0; i--)
                ReleaseModel(models[i]);
        }

        internal void ReleaseModel(StudioModelStatWrapper model)
        {
            if (selectedModel == model)
            {
                selectedModel = null;
            }

            try
            {
                var go = model.obj as GameObject;
                if (go != null)
                {
                    ModelGizmoManager.instance.RemoveGizmo(go);
                    UnityEngine.Object.Destroy(go);
                }

                ModelInstance instance;
                if (_disposables.TryGetValue(model, out instance))
                {
                    instance.Dispose();
                    _disposables.Remove(model);
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }

            _models.Remove(model);
            _modelContents.Remove(model);
            _attachStates.Remove(model);
            _rotationCaches.Remove(model);
            history.Forget(model);
        }

        /// <summary>外から破棄された配置を一覧から外して資源を返す。履歴には積まない。毎フレーム呼ぶ</summary>
        public void ReleaseDestroyedModels()
        {
            List<StudioModelStatWrapper> destroyed = null;
            foreach (var model in _models)
            {
                if (model.obj is GameObject go && go == null)
                {
                    if (destroyed == null)
                    {
                        destroyed = new List<StudioModelStatWrapper>();
                    }
                    destroyed.Add(model);
                }
            }

            if (destroyed == null)
            {
                return;
            }

            history.RunSuppressed(() =>
            {
                foreach (var model in destroyed)
                {
                    MTEUtils.LogWarning("配置したモデルが外から破棄されたため片付けます。{0}", model.displayName);
                    ReleaseModel(model);
                }
            });
            modItemManager.UpdateModelItems();
        }

        public void DeleteAll()
        {
            selectedModel = null;

            history.RunSuppressed(() =>
            {
                foreach (var model in modelList)
                {
                    ReleaseModel(model);
                }
            });
            history.InvalidateAll();

            _models.Clear();
            _modelContents.Clear();
            _disposables.Clear();
            _attachStates.Clear();
            _rotationCaches.Clear();

            if (_parentGo != null)
            {
                UnityEngine.Object.Destroy(_parentGo);
            }
            _parentGo = null;
        }

        private const string StartupPresetSceneName = "SceneWorld";

        private bool _startupPresetPending = false;

        public void OnSceneLoaded(string sceneName)
        {
            _startupPresetPending = sceneName == StartupPresetSceneName
                && !string.IsNullOrEmpty(config.startupPresetName);
        }

        public void ApplyPendingStartupPreset()
        {
            if (!_startupPresetPending)
            {
                return;
            }

            if (modItemManager.modFileIndex == null)
            {
                modItemManager.BuildModFileIndexIfNeeded();
                return;
            }

            _startupPresetPending = false;
            LoadPreset(config.startupPresetName);
            modItemManager.UpdateModelItems();
        }

        private static string GetPresetPath(string name)
            => MTEUtils.CombinePaths(PluginUtils.ModelPresetDirPath, name + ".xml");

        private static string SanitizePresetName(string name)
        {
            if (name == null)
            {
                return string.Empty;
            }

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c.ToString(), "");
            }

            return name.Trim();
        }

        /// <summary>拡張子なし、名前順</summary>
        public List<string> GetPresetNames()
        {
            try
            {
                var names = new List<string>();
                foreach (var path in Directory.GetFiles(PluginUtils.ModelPresetDirPath, "*.xml"))
                {
                    names.Add(Path.GetFileNameWithoutExtension(path));
                }

                names.Sort();
                return names;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                return new List<string>();
            }
        }

        public void DeletePreset(string name)
        {
            try
            {
                var safeName = SanitizePresetName(name);
                if (safeName.Length == 0)
                {
                    return;
                }

                var path = GetPresetPath(safeName);
                if (File.Exists(path))
                {
                    File.Delete(path);
                    MTEUtils.Log("配置プリセットを削除しました。{0}", safeName);
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("配置プリセットの削除に失敗しました");
                MTEUtils.LogException(e);
            }
        }

        public void SavePreset(string name)
        {
            var safeName = SanitizePresetName(name);
            if (safeName.Length == 0)
            {
                MTEUtils.LogWarning("プリセット名が空です");
                return;
            }

            var path = GetPresetPath(safeName);
            var tempPath = path + ".tmp";

            try
            {
                var preset = BuildPreset();

                var serializer = new XmlSerializer(typeof(ModelPlacementPreset));
                using (var stream = new FileStream(tempPath, FileMode.Create))
                {
                    serializer.Serialize(stream, preset);
                }

                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tempPath, path);

                MTEUtils.Log("配置プリセットを保存しました。{0} ({1}体)", safeName, preset.items.Count);
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("配置プリセットの保存に失敗しました");
                MTEUtils.LogException(e);

                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch (Exception e2)
                {
                    MTEUtils.LogException(e2);
                }
            }
        }

        /// <summary>今の配置をすべて置き換える</summary>
        public bool LoadPreset(string name)
        {
            try
            {
                var safeName = SanitizePresetName(name);
                var path = GetPresetPath(safeName);
                if (safeName.Length == 0 || !File.Exists(path))
                {
                    MTEUtils.LogWarning("配置プリセットがありません。{0}", path);
                    return false;
                }

                ModelPlacementPreset preset;
                var serializer = new XmlSerializer(typeof(ModelPlacementPreset));
                using (var stream = new FileStream(path, FileMode.Open))
                {
                    preset = (ModelPlacementPreset)serializer.Deserialize(stream);
                }

                var restored = ApplyPreset(preset);

                MTEUtils.Log("配置プリセットを復元しました。{0} ({1}/{2}体)", safeName, restored, preset.items.Count);
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogWarning("配置プリセットの復元に失敗しました");
                MTEUtils.LogException(e);
                return false;
            }
        }

        private ModelPlacementPreset BuildPreset()
        {
            var preset = new ModelPlacementPreset();

            foreach (var model in _models)
            {
                var item = BuildPresetItem(model);
                if (item != null)
                {
                    preset.items.Add(item);
                }
            }

            return preset;
        }

        /// <summary>破棄済みなら null</summary>
        internal ModelPlacementPresetItem BuildPresetItem(StudioModelStatWrapper model)
        {
            var go = model?.obj as GameObject;
            if (go == null)
            {
                return null;
            }

            var t = go.transform;
            var attach = GetAttachState(model);
            var euler = GetEulerAngles(model);
            var fileName = model.infoWrapper?.fileName;
            return new ModelPlacementPresetItem
            {
                fileName = fileName,
                filePath = model.infoWrapper?.filePath,
                type = model.infoWrapper?.placementType ?? ModelPlacementType.Mod,
                directoryName = model.isDirectory ? model.displayName : null,
                group = model.group,
                visible = model.visible,
                skyVisible = model.skyVisible,
                collisionEnabled = model.collisionEnabled,
                posX = t.localPosition.x, posY = t.localPosition.y, posZ = t.localPosition.z,
                rotX = euler.x, rotY = euler.y, rotZ = euler.z,
                sclX = t.localScale.x, sclY = t.localScale.y, sclZ = t.localScale.z,
                attachMaidGuid = attach?.maidGuid,
                attachBoneName = attach?.boneName,
                attachModelName = attach?.parentModelName,
                layer = go.layer,
            };
        }

        /// <summary>今の配置をすべて置き換え、復元できた数を返す</summary>
        internal int ApplyPreset(ModelPlacementPreset preset)
        {
            DeleteAll();

            if (preset.version < ModelPlacementPreset.AttachGuidVersion)
            {
                MTEUtils.LogWarning(
                    "旧形式(version {0})の配置プリセットのため、アタッチ情報は復元されません", preset.version);
            }

            var restored = 0;
            var pending = new List<KeyValuePair<StudioModelStatWrapper, ModelPlacementPresetItem>>();
            history.RunSuppressed(() =>
            {
                foreach (var item in preset.items)
                {
                    var model = RestoreModel(item);
                    if (model == null)
                    {
                        continue;
                    }
                    restored++;
                    if (!string.IsNullOrEmpty(item.attachModelName) && GetAttachState(model) == null)
                    {
                        pending.Add(new KeyValuePair<StudioModelStatWrapper, ModelPlacementPresetItem>(model, item));
                    }
                }

                foreach (var pair in pending)
                {
                    if (!RestoreAttachState(pair.Key, pair.Value))
                    {
                        MTEUtils.LogWarning("アタッチ先モデルが見つからないためワールド配置に戻します。{0}",
                            pair.Value.attachModelName);
                    }
                    ApplyTransform(pair.Key, pair.Value);
                }
            });

            selectedModel = null;

            return restored;
        }

        private const string MenuExtension = ".menu";

        private LoadedModel LoadPresetModel(ModelPlacementPresetItem item)
        {
            if (item.type == ModelPlacementType.Directory) return LoadDirectory(item.directoryName);
            if (item.type == ModelPlacementType.Prefab)
            {
                return LoadGameModel(item.fileName);
            }
            var filePath = ResolveMenuPath(item);
            if (filePath == null)
            {
                MTEUtils.LogWarning("menuが見つかりません。{0}", item.fileName);
                return null;
            }
            return LoadModModel(item.fileName, filePath);
        }

        internal StudioModelStatWrapper RestoreModel(ModelPlacementPresetItem item)
        {
            var wrapper = Register(LoadPresetModel(item), item.group, item.visible, SpawnPoint.Default());
            if (wrapper?.obj as GameObject == null)
            {
                return null;
            }

            RestoreAttachState(wrapper, item);
            ApplyModelSettings(wrapper, item);
            return wrapper;
        }

        private void ApplyModelSettings(StudioModelStatWrapper wrapper, ModelPlacementPresetItem item)
        {
            wrapper.collisionEnabled = item.collisionEnabled;
            wrapper.skyVisible = item.skyVisible;
            ApplyTransform(wrapper, item);
            ApplyLayer(wrapper, item);
        }

        private static string ResolveMenuPath(ModelPlacementPresetItem item)
        {
            if (!string.IsNullOrEmpty(item.filePath) && File.Exists(item.filePath))
            {
                return item.filePath;
            }

            var nearDirectory = string.IsNullOrEmpty(item.filePath) ? null : Path.GetDirectoryName(item.filePath);
            return modItemManager.modFileIndex?.Resolve(item.fileName, nearDirectory);
        }

        /// <summary>アタッチ先は変えない</summary>
        internal void ApplyTransform(StudioModelStatWrapper model, ModelPlacementPresetItem item)
        {
            var go = model?.obj as GameObject;
            if (go == null)
            {
                return;
            }

            var t = go.transform;
            t.localPosition = new Vector3(item.posX, item.posY, item.posZ);
            SetEulerAngles(model, new Vector3(item.rotX, item.rotY, item.rotZ));
            t.localScale = new Vector3(item.sclX, item.sclY, item.sclZ);
        }

        private void ApplyLayer(StudioModelStatWrapper model, ModelPlacementPresetItem item)
        {
            var go = model?.obj as GameObject;
            if (go == null || !IsValidLayer(item.layer))
            {
                return;
            }

            SetModelLayer(model, go, item.layer);
        }

        private void SetModelLayer(StudioModelStatWrapper model, GameObject go, int layer)
        {
            go.layer = layer;
            GameObject content;
            if (_modelContents.TryGetValue(model, out content) && content != null)
            {
                SetLayerRecursively(content, layer);
            }
            else
            {
                SetLayerRecursively(go, layer);
            }
        }

        private int ResolveGroup(string fileName, int hint)
        {
            var used = new HashSet<string>();
            foreach (var model in _models)
            {
                used.Add(model.name);
            }

            if (!used.Contains(GetModelName(fileName, hint)))
            {
                return hint;
            }

            if (!used.Contains(GetModelName(fileName, 0)))
            {
                return 0;
            }
            for (int group = 2; ; group++)
            {
                if (!used.Contains(GetModelName(fileName, group)))
                {
                    return group;
                }
            }
        }

        private static string GetModelName(string fileName, int group)
        {
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            return group == 0 ? baseName : baseName + " (" + group + ")";
        }

        private static int GetModelLayer()
        {
            return ToLayer(config.defaultModelLayerType);
        }

        public static int ToLayer(ModelLayerType layerType)
        {
            if (layerType != ModelLayerType.Charactor)
            {
                return DefaultLayer;
            }

            var layer = LayerMask.NameToLayer(CharactorLayerName);
            return layer >= 0 ? layer : FallbackCharactorLayer;
        }

        private static bool IsValidLayer(int layer)
        {
            return layer >= 0 && layer <= MaxLayer;
        }

        /// <summary>Charactor 以外の番号はすべて Default 扱いにする</summary>
        public static ModelLayerType ToLayerType(int layer)
        {
            return layer == ToLayer(ModelLayerType.Charactor)
                ? ModelLayerType.Charactor
                : ModelLayerType.Default;
        }

        public ModelLayerType GetLayerType(StudioModelStatWrapper model)
        {
            var go = model?.obj as GameObject;
            return go != null ? ToLayerType(go.layer) : config.defaultModelLayerType;
        }

        public void SetLayerType(StudioModelStatWrapper model, ModelLayerType layerType)
        {
            if (!Owns(model))
            {
                return;
            }

            var go = model.obj as GameObject;
            if (go == null || ToLayerType(go.layer) == layerType)
            {
                return;
            }

            var historyState = history.TryCaptureState(model);

            SetModelLayer(model, go, ToLayer(layerType));

            history.RegisterLayer(model, historyState, layerType);
        }

        internal void SetLayer(StudioModelStatWrapper model, int layer)
        {
            var go = Owns(model) ? model.obj as GameObject : null;
            if (go == null || !IsValidLayer(layer))
            {
                return;
            }

            SetModelLayer(model, go, layer);
        }

        private GameObject GetOrCreateParent()
        {
            if (_parentGo == null)
            {
                _parentGo = new GameObject(ParentObjectName);
            }
            return _parentGo;
        }

        private void AddGizmo(GameObject target)
        {
            ModelGizmoManager.instance.AddGizmo(target);
        }

        private void ApplyDragType()
        {
            ModelGizmoManager.instance.SetToolAndVisible(
                ToGizmoTool(_dragType), _isModelEditMode && _dragType != GizmoDragType.None);
        }

        public static GizmoTool ToGizmoTool(GizmoDragType dragType)
        {
            switch (dragType)
            {
                case GizmoDragType.Move: return GizmoTool.Move;
                case GizmoDragType.Rotate: return GizmoTool.Rotate;
                case GizmoDragType.Scale: return GizmoTool.Scale;
                default: return GizmoTool.None;
            }
        }

        private void UpdateGizmoKeyInput()
        {
            if (!_isModelEditMode)
            {
                return;
            }

            if (config.GetKeyDown(KeyBindType.GizmoMove))
            {
                dragType = GizmoDragType.Move;
            }
            if (config.GetKeyDown(KeyBindType.GizmoRotate))
            {
                dragType = GizmoDragType.Rotate;
            }
            if (config.GetKeyDown(KeyBindType.GizmoScale))
            {
                dragType = GizmoDragType.Scale;
            }
        }

        public static GizmoDragType FromGizmoTool(GizmoTool tool)
        {
            switch (tool)
            {
                case GizmoTool.Move: return GizmoDragType.Move;
                case GizmoTool.Rotate: return GizmoDragType.Rotate;
                case GizmoTool.Scale: return GizmoDragType.Scale;
                default: return GizmoDragType.None;
            }
        }
    }
}
