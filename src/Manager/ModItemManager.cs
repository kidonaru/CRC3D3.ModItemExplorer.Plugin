using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using COM3D2.MotionTimelineEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class ModItemManager : ManagerBase
    {
        public static readonly string OfficialDirName = "Official";
        public static readonly string ModDirName = "Mod";
        public static readonly string ModDirPath = Path.Combine(BepInEx.Paths.GameRootPath, ModDirName);
        public static readonly string ModelDirName = "Model";
        public static readonly string SearchDirName = "Search";
        public static readonly string FavoriteDirName = "Favorite";
        public static readonly string HistoryDirName = "History";

        private static ModItemManager _instance;
        public static ModItemManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ModItemManager();
                }
                return _instance;
            }
        }

        public DirItem rootItem { get; private set; } = new DirItem
        {
            name = "Root",
            itemName = "",
            itemPath = "",
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public DirItem officialRootItem { get; private set; } = new DirItem
        {
            name = "公式",
            itemName = OfficialDirName,
            itemPath = OfficialDirName,
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public DirItem modRootItem { get; private set; } = new DirItem
        {
            name = "Mod",
            itemName = ModDirName,
            itemPath = ModDirName,
            canFavorite = false,
            fullPath = ModDirPath,
            children = new List<ITileViewContent>(16),
        };

        public DirItem modelRootItem { get; private set; } = new DirItem
        {
            name = "配置中",
            itemName = ModelDirName,
            itemPath = ModelDirName,
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public DirItem templateRootItem { get; } = new DirItem
        {
            name = "テンプレート",
            itemName = "Templates",
            itemPath = "Templates",
            canFavorite = false,
            children = new List<ITileViewContent>(),
        };

        public TempDirItem searchRootItem { get; private set; } = new TempDirItem
        {
            name = "検索結果",
            itemName = SearchDirName,
            itemPath = SearchDirName,
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public TempDirItem favoriteRootItem { get; private set; } = new TempDirItem
        {
            name = "お気に入り",
            itemName = FavoriteDirName,
            itemPath = FavoriteDirName,
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public TempDirItem historyRootItem { get; private set; } = new TempDirItem
        {
            name = "履歴",
            itemName = HistoryDirName,
            itemPath = HistoryDirName,
            canFavorite = false,
            children = new List<ITileViewContent>(16),
        };

        public bool isLoading { get; private set; }
        public int modMenuLoadedIndex { get; private set; }
        public int modMenuTotalCount { get; private set; }
        public string com3d2Directory { get; private set; } = "";
        public int com3d2ItemCount { get; private set; }
        private readonly object _archiveLock = new object();
        private ComArcReader _archive;

        /// <summary>CRC と COM3D2 の Mod フォルダーの索引。Load のたびに作り直す。最初の Load の前は null</summary>
        public ModFileIndex modFileIndex { get; private set; }

        public enum LoadState
        {
            None,
            LoadBgObjectItems,
            LoadModItems,
            CollectVariationMenu,
        }

        public LoadState loadState { get; private set; }

        private static int _treeVersion = 0;

        /// <summary>アイテムツリーの子の増減・並べ替えのたびに増える</summary>
        public static int treeVersion => Thread.VolatileRead(ref _treeVersion);

        public static void NotifyTreeChanged()
        {
            Interlocked.Increment(ref _treeVersion);
        }

        public static readonly int menuCapacity = 1024 * 16;

        private Dictionary<string, MenuInfo> _menuMap = new Dictionary<string, MenuInfo>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, ModItemBase> _itemPathMap = new Dictionary<string, ModItemBase>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, ModItemBase> _itemNameMap = new Dictionary<string, ModItemBase>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private Dictionary<int, string> _variationMenuPathMap = new Dictionary<int, string>(menuCapacity);
        private Dictionary<string, List<MenuInfo>> _variationMenuMap = new Dictionary<string, List<MenuInfo>>(1024);

        private Dictionary<string, BgObjectInfo> _bgObjectInfoMap = new Dictionary<string, BgObjectInfo>(512, StringComparer.OrdinalIgnoreCase);

        public static readonly string OfficialBgObjectDirName = "背景オブジェクト";

        public static Config config => ConfigManager.instance.config;

        private ModItemManager()
        {
        }

        public override void Init()
        {
            rootItem.AddChild(officialRootItem);
            rootItem.AddChild(modRootItem);
            rootItem.AddChild(modelRootItem);
            rootItem.AddChild(templateRootItem);
            rootItem.AddChild(searchRootItem);
            rootItem.AddChild(favoriteRootItem);
            rootItem.AddChild(historyRootItem);

            InitItemCache();
        }

        public void InitItemCache()
        {
            _itemNameMap.Clear();
            _itemPathMap.Clear();

            searchTargetDirItem = null;
            searchPattern = string.Empty;
            _searchTempItems.Clear();

            foreach (ModItemBase item in rootItem.children)
            {
                RemoveItemChildren(item);
                _itemPathMap[item.itemPath] = item;
            }

            try
            {
                if (!Directory.Exists(TemplateDirectory)) return;
                foreach (var path in Directory.GetFiles(TemplateDirectory, "*.xml"))
                {
                    try
                    {
                        AddTemplate(path, ModelTemplate.Read(path));
                    }
                    catch (Exception e)
                    {
                        MTEUtils.LogWarning("テンプレートを読み込めません。{0}", path);
                        MTEUtils.LogException(e);
                    }
                }
                SortItemChildren(templateRootItem);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private static string TemplateDirectory => Path.Combine(PluginUtils.PluginConfigDirPath, "ModelTemplates");

        private ModelTemplateItem AddTemplate(string path, ModelTemplate template)
        {
            var item = new ModelTemplateItem
            {
                name = Path.GetFileNameWithoutExtension(path),
                itemName = Path.GetFileName(path),
                itemPath = Path.Combine(templateRootItem.itemPath, Path.GetFileName(path)),
                fullPath = path,
                itemType = ModItemType.Template,
                tag = "テンプレート",
                tagColor = Color.gray,
                lastWriteAt = GetLastWriteAt(path),
                template = template,
            };
            templateRootItem.AddChild(item);
            _itemPathMap[item.itemPath] = item;
            return item;
        }

        public bool TryRegisterTemplate(string name, StudioModelStatWrapper root, out string error)
        {
            if (isLoading || !placer.HasChildren(root))
            {
                error = "読み込み完了後に親モデルを選択してください。";
                return false;
            }
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                error = "ファイル名に使える文字で入力してください。";
                return false;
            }

            try
            {
                var path = Path.Combine(TemplateDirectory, name + ".xml");
                if (File.Exists(path))
                {
                    error = "同名のテンプレートがあります。別の名前を入力してください。";
                    return false;
                }
                var template = placer.BuildTemplate(root);
                Directory.CreateDirectory(TemplateDirectory);
                template.Save(path);
                var item = AddTemplate(path, template);
                placer.CaptureTemplateThumbnail(item, root);
                SortItemChildren(templateRootItem);
                UpdateSearchItems();
                error = null;
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                error = "テンプレートを登録できませんでした。";
                return false;
            }
        }

        public override void OnLoad()
        {
            if (_menuMap.Count == 0)
            {
                Load();
            }
        }

        public void Load(bool rebuild = false, bool reset = false)
        {
            if (isLoading)
            {
                return;
            }

            isLoading = true;
            loadState = LoadState.None;
            modMenuLoadedIndex = 0;
            modMenuTotalCount = 0;

            _variationMenuPathMap.Clear();
            _variationMenuMap.Clear();

            OfficialBgObjectLoader.PrepareOnMainThread();

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    BuildIndexes();

                    if (reset)
                    {
                        _menuMap.Clear();
                        InitItemCache();
                    }
                    else if (rebuild)
                    {
                        InitItemCache();
                    }

                    if (_menuMap.Count == 0)
                    {
                        LoadMenuCache();
                    }

                    LoadModItems(".menu");
                    LoadBgObjectItems();
                    ValidateItemChildren(officialRootItem);
                    SortItemChildren(officialRootItem);

                    ValidateItemChildren(modRootItem);
                    SortItemChildren(modRootItem);

                    SaveMenuCache();

                    CollectVariationMenu();
                    UpdateSearchItems();
                    UpdateFavoriteItems();
                    UpdateHistoryItems();
                    ResetFlatView();

                    _variationMenuPathMap.Clear();
                    _variationMenuMap.Clear();

                    MTEUtils.EnqueueAction(() =>
                    {
                        UpdateModelItems();
                        GC.Collect();
                        isLoading = false;
                    });
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                    isLoading = false;
                }
            });
        }

        private bool _modFileIndexRequested = false;

        /// <summary>メニューを読まずに索引だけをワーカーで作る。作り終えると modFileIndex が入る</summary>
        public void BuildModFileIndexIfNeeded()
        {
            if (modFileIndex != null || isLoading || _modFileIndexRequested)
            {
                return;
            }

            _modFileIndexRequested = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    BuildIndexes();
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            });
        }

        private void BuildIndexes()
        {
            void Warn(string message) => MTEUtils.LogWarning("{0}", message);
            var items = new Dictionary<string, BgObjectInfo>(StringComparer.OrdinalIgnoreCase);
            var root = ComPrefabCatalog.ResolveDirectory(config.com3d2Directory);
            var index = ModFileIndexBuilder.BuildForGames(BepInEx.Paths.GameRootPath, root, Warn);
            var mods = ModBgObjectCatalog.Load(index, NeiReader.ReadRows, Warn);
            foreach (var info in OfficialBgObjectLoader.LoadAll().Concat(mods))
                items[info.assetName] = info;
            var cached = ComPrefabCatalog.Load(root, Warn);
            lock (_archiveLock)
            {
                CloseArchive();
                var prefabs = LoadArchive(root, Warn);
                foreach (var info in cached.Concat(prefabs))
                    items[info.assetName] = info;
                com3d2Directory = root;
                com3d2ItemCount = items.Values.Count(info => info.isCom3d2);
                _bgObjectInfoMap = items;
                modFileIndex = index;
            }
        }

        private List<BgObjectInfo> LoadArchive(string root, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(Path.Combine(root, "GameData")))
                return new List<BgObjectInfo>();
            try
            {
                _archive = new ComArcReader(root);
                return _archive.ReadCatalog(warn);
            }
            catch (Exception e)
            {
                CloseArchive();
                warn($"COM3D2 のアーカイブを読めませんでした。{root} ({e.Message})");
                return new List<BgObjectInfo>();
            }
        }

        internal void CloseArchive()
        {
            lock (_archiveLock)
            {
                _archive?.Dispose();
                _archive = null;
            }
        }

        internal ModelInstance LoadComPrefab(string assetName)
        {
            lock (_archiveLock)
            {
                var info = GetBgObjectInfo(assetName);
                if (info == null) throw new FileNotFoundException($"COM3D2 のアイテムが見つかりません。{assetName}");
                if (info.resourceId != 0)
                    return ComPrefabLoader.Load(assetName, _archive.Resources.ReadPrefab(info.resourceId));
                if (info.arcFile == null)
                    return ComPrefabLoader.Load(assetName, info.cachePath);
                var path = Path.Combine(com3d2Directory, "GameData", info.arcFile);
                return AssetBgLoader.Load(assetName, path, () => _archive.Read(info.arcFile));
            }
        }

        public T GetItemByPath<T>(string path)
            where T : ModItemBase
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }
            return _itemPathMap.GetOrDefault(path) as T;
        }

        public T GetItemByName<T>(string name)
            where T : ModItemBase
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            return _itemNameMap.GetOrDefault(name) as T;
        }

        private void AddItemHistory(ModItemBase item)
        {
            itemHistoryManager.Add(item.itemPath);
            UpdateHistoryItems();
        }

        private static SelfModelPlacer placer => SelfModelPlacer.instance;

        /// <summary>item を画面中心の先に仮配置する。置けない item なら仮配置を消す</summary>
        public void PreviewModel(ModItemBase item)
        {
            if (item is ModelTemplateItem templateItem)
            {
                placer.ShowTemplatePreview(templateItem);
            }
            else if (item is BgObjectItem bgObjectItem && bgObjectItem.info != null)
            {
                placer.ShowGamePreview(bgObjectItem.info.assetName);
            }
            else if (item is MenuItem menuItem && menuItem.variationMenu != null)
            {
                placer.ShowModPreview(menuItem.variationMenu.fileName, menuItem.variationMenu.filePath);
            }
            else
            {
                placer.ClearPreview();
            }
        }

        /// <summary>item を仮配置の位置に置く</summary>
        public void CreateModel(ModItemBase item)
        {
            if (item == null)
            {
                return;
            }

            PreviewModel(item);
            if (!placer.hasPreview)
            {
                MTEUtils.LogWarning("モデルを配置できません。" + item.itemPath);
                return;
            }

            if (placer.CommitPreview(NextGroup(item), true) == null)
            {
                return;
            }

            UpdateModelItems();
            AddItemHistory(item);
        }

        private int NextGroup(ModItemBase item)
        {
            var menu = (item as MenuItem)?.variationMenu;
            if (menu == null)
            {
                return 0;
            }

            foreach (var model in modelPlacerManager.modelList)
            {
                if (model.infoWrapper?.fileName == menu.fileName)
                {
                    var nextGroup = model.group + 1;
                    if (nextGroup == 1) nextGroup = 2;
                    return nextGroup;
                }
            }
            return 0;
        }

        public void DelItem(ModItemBase item)
        {
            if (item == null)
            {
                return;
            }

            if (item.itemType == ModItemType.Model)
            {
                try
                {
                    var modelItem = item as IModelItem;
                    modelPlacerManager.DeleteModel(modelItem?.model);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
                UpdateModelItems();
                return;
            }
        }

        private static string WildCardMatchEvaluator(Match match)
        {
            string value = match.Value;
            if (value.Equals("?"))
            {
                return ".";
            }
            if (value.Equals("*"))
            {
                return ".*";
            }
            return Regex.Escape(value);
        }

        private void SaveMenuCache()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] SaveMenuCache");

            var tempPath = PluginUtils.MenuCachePath + ".tmp";
            try
            {
                using (var binaryWriter = new BinaryWriter(File.Open(tempPath, FileMode.Create)))
                {
                    binaryWriter.Write(MenuInfo.CacheVersion);
                    foreach (var menu in _menuMap.Values)
                    {
                        menu?.Serialize(binaryWriter);
                    }
                }

                if (File.Exists(PluginUtils.MenuCachePath))
                {
                    File.Delete(PluginUtils.MenuCachePath);
                }
                File.Move(tempPath, PluginUtils.MenuCachePath);
            }
            catch (Exception e)
            {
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

        public void ResetItems()
        {
            _menuMap.Clear();
            InitItemCache();
        }

        private bool LoadMenuCache()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadMenuCache");
            try
            {
                if (!File.Exists(PluginUtils.MenuCachePath))
                {
                    return false;
                }

                using (var binaryReader = new BinaryReader(File.OpenRead(PluginUtils.MenuCachePath)))
                {
                    var version = binaryReader.ReadInt32();
                    if (version != MenuInfo.CacheVersion)
                    {
                        MTEUtils.LogWarning("キャッシュのバージョンが古いため再更新します。version={0}", version);
                        return false;
                    }

                    while (binaryReader.BaseStream.Position < binaryReader.BaseStream.Length)
                    {
                        var menu = MenuInfo.Deserialize(binaryReader);
                        _menuMap[menu.fileName] = menu;
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                return false;
            }
        }

        public void DeleteMenuCache()
        {
            try
            {
                if (File.Exists(PluginUtils.MenuCachePath))
                {
                    File.Delete(PluginUtils.MenuCachePath);
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void LoadBgObjectItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadBgObjectItems");
            loadState = LoadState.LoadBgObjectItems;

            var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var info in _bgObjectInfoMap.Values)
            {
                try
                {
                    var directory = info.neiPath != null
                        ? Path.Combine(ModDirName, Path.GetDirectoryName(GetModRelativePath(info.neiPath)))
                        : MTEUtils.CombinePaths(OfficialDirName, info.isCom3d2 ? "COM3D2" : OfficialBgObjectDirName, info.category);
                    var name = info.name;
                    if (info.neiPath != null)
                        foreach (var ch in Path.GetInvalidFileNameChars())
                            name = name.Replace(ch, '_');

                    var itemPath = MTEUtils.CombinePaths(directory, name);
                    var existing = GetItemByPath<ModItemBase>(itemPath);
                    if ((existing != null && !(existing is BgObjectItem)) || !usedPaths.Add(itemPath))
                    {
                        itemPath = MTEUtils.CombinePaths(directory, name + "_" + info.assetName);
                        usedPaths.Add(itemPath);
                    }

                    GetOrCreateBgObjectItem(itemPath, info);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
        }

        private bool IsVisibleMenu(MenuInfo menu)
        {
            if (menu.isHidden || menu.isMan)
            {
                return false;
            }

            if (string.IsNullOrEmpty(menu.modelFileName))
            {
                return false;
            }

            if (menu.fileName.EndsWith("_del.menu", StringComparison.Ordinal) ||
                menu.fileName.EndsWith("_del_folder.menu", StringComparison.Ordinal))
            {
                return false;
            }

            return true;
        }

        private void LoadModItems(string extension)
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadItems {0}", extension);
            loadState = LoadState.LoadModItems;

            string[] menuFilePaths = modFileIndex.FilesWithExtension(extension).ToArray();

            modMenuTotalCount = menuFilePaths.Length;
            for (modMenuLoadedIndex = 0; modMenuLoadedIndex < modMenuTotalCount; modMenuLoadedIndex++)
            {
                try
                {
                    var menuFilePath = menuFilePaths[modMenuLoadedIndex];
                    var lastWriteAt = GetLastWriteAt(menuFilePath);

                    var menu = GetOrLoadModMenu(menuFilePath, lastWriteAt);
                    if (menu == null)
                    {
                        MTEUtils.LogWarning("Menuのロードに失敗しました。" + menuFilePath);
                        continue;
                    }

                    if (!IsVisibleMenu(menu))
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(menu.variationBaseFileName))
                    {
                        _variationMenuPathMap[menu.rid] = menuFilePath;
                        _variationMenuMap.GetOrCreate(
                            menu.variationBaseFileName,
                            () => new List<MenuInfo>(8)).Add(menu);
                        continue;
                    }

                    var itemPath = GetModItemPath(menu, GetModRelativePath(menuFilePath));
                    GetOrCreateMenuItem(itemPath, menu, ModItemType.Mod, menuFilePath);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
        }

        public void DumpDuplicatedMods(List<string> patterns)
        {
            MTEUtils.Log("[ModMenuItemManager] DumpDuplicatedMods");

            if (isLoading)
            {
                return;
            }

            isLoading = true;
            loadState = LoadState.None;
            modMenuLoadedIndex = 0;
            modMenuTotalCount = 0;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    foreach (var pattern in patterns)
                    {
                        DumpDuplicatedModsInternal(pattern);
                    }
                    isLoading = false;
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                    isLoading = false;
                }
            });
        }

        private void DumpDuplicatedModsInternal(string searchPattern)
        {
            string[] menuFilePaths = modFileIndex.FilesWithExtension(searchPattern.TrimStart('*')).ToArray();

            var duplicatedModMap = new Dictionary<string, List<string>>(menuFilePaths.Length, StringComparer.OrdinalIgnoreCase);
            foreach (var menuFilePath in menuFilePaths)
            {
                duplicatedModMap.GetOrCreate(Path.GetFileName(menuFilePath)).Add(menuFilePath);
            }

            foreach (var pair in duplicatedModMap)
            {
                if (pair.Value.Count > 1)
                {
                    MTEUtils.LogWarning("Duplicated Mod: {0}", pair.Key);
                    foreach (var path in pair.Value)
                    {
                        MTEUtils.Log("  {0}", path);
                    }
                }
            }
        }

        private string GetModItemPath(MenuInfo menu, string filePath)
        {
            if (config.groupModItemsByMPN)
            {
                var partName = menu.maidPartType.ToName();
                return MTEUtils.CombinePaths(ModDirName, partName, menu.fileName);
            }
            return MTEUtils.CombinePaths(ModDirName, filePath);
        }

        public MenuInfo GetMenu(string menuFileName)
        {
            if (string.IsNullOrEmpty(menuFileName))
            {
                return null;
            }

            if (!menuFileName.EndsWith(".menu", StringComparison.OrdinalIgnoreCase) &&
                !menuFileName.EndsWith(".mod", StringComparison.OrdinalIgnoreCase))
            {
                menuFileName += ".menu";
            }

            return _menuMap.GetOrDefault(menuFileName);
        }

        public BgObjectInfo GetBgObjectInfo(string fileName)
        {
            return _bgObjectInfoMap.GetOrDefault(fileName);
        }

        private static bool IsPrefabModel(StudioModelStatWrapper model)
        {
            return model?.infoWrapper?.placementType == ModelPlacementType.Prefab;
        }

        public string GetModelBaseName(StudioModelStatWrapper model)
        {
            var fileName = model?.infoWrapper?.fileName;

            var menuName = GetMenu(fileName)?.name;
            if (!string.IsNullOrEmpty(menuName))
            {
                return menuName;
            }

            var bgObjectName = GetBgObjectInfo(fileName)?.name;
            if (!string.IsNullOrEmpty(bgObjectName))
            {
                return bgObjectName;
            }

            return null;
        }

        public string GetModelDisplayName(StudioModelStatWrapper model)
        {
            if (model == null)
            {
                return null;
            }

            if (model.isDirectory) return model.displayName;
            var baseName = GetModelBaseName(model);
            if (string.IsNullOrEmpty(baseName))
            {
                return model.displayName;
            }

            return model.group == 0 ? baseName : baseName + " (" + model.group + ")";
        }

        public Texture2D GetModelThum(StudioModelStatWrapper model)
        {
            var fileName = model?.infoWrapper?.fileName;
            var manager = TextureManager.instance;
            if (IsPrefabModel(model))
            {
                return manager.modelThumbnails.GetPrefab(fileName);
            }

            var menu = GetMenu(fileName);
            return string.IsNullOrEmpty(menu?.iconName)
                ? manager.modelThumbnails.Get(menu?.fileName ?? fileName)
                : manager.GetTexture(menu.iconName, menu.iconData);
        }

        private MenuInfo GetOrLoadModMenu(string menuFilePath, long lastWriteAt)
        {
            var menuFileName = Path.GetFileName(menuFilePath);
            var menu = GetMenu(menuFileName);
            if (menu != null && menu.lastWriteAt == lastWriteAt &&
                string.Equals(menu.filePath, menuFilePath, StringComparison.OrdinalIgnoreCase))
            {
                return menu;
            }

            menu = ModMenuLoader.LoadDirect(menuFileName, menuFilePath);
            if (menu != null)
            {
                menu.lastWriteAt = lastWriteAt;
                _menuMap[menuFileName] = menu;
            }
            return menu;
        }

        private List<ITileViewContent> _validateItems = new List<ITileViewContent>(menuCapacity);
        public void ValidateItemChildren(ModItemBase parentItem)
        {
            _validateItems.Clear();
            parentItem.GetAllChildren(_validateItems);

            foreach (ModItemBase item in _validateItems)
            {
                ValidateItemFile(item);
            }
            foreach (ModItemBase item in _validateItems)
            {
                ValidateItemDir(item);
            }
        }

        private void ValidateItemFile(ModItemBase item)
        {
            if (item == null || item.isDir)
            {
                return;
            }

            try
            {
                if (item is BgObjectItem bg && bg.info != GetBgObjectInfo(bg.info.assetName))
                {
                    RemoveItem(item);
                    return;
                }
                if (!string.IsNullOrEmpty(item.fullPath))
                {
                    if (!File.Exists(item.fullPath))
                    {
                        RemoveItem(item);
                    }
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void ValidateItemDir(ModItemBase item)
        {
            if (item == null || !item.isDir)
            {
                return;
            }

            try
            {
                if (item.children == null || item.children.Count == 0)
                {
                    RemoveItem(item);
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void CollectVariationMenu()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] CollectVariationMenu");
            loadState = LoadState.CollectVariationMenu;

            foreach (var kvp in _variationMenuMap)
            {
                try
                {
                    var baseFileName = kvp.Key;
                    var variationMenuList = kvp.Value;

                    if (variationMenuList.Count == 0)
                    {
                        continue;
                    }

                    variationMenuList.Sort(CompareMenu);

                    var baseItem = GetItemByName<MenuItem>(baseFileName);

                    if (baseItem == null)
                    {
                        var baseMenu = variationMenuList[0];
                        if (_variationMenuPathMap.TryGetValue(baseMenu.rid, out var menuFilePath))
                        {
                            MTEUtils.LogDebug("バリエーション元として表示: {0} {1}", baseMenu.name, baseMenu.fileName);
                            var itemPath = GetModItemPath(baseMenu, GetModRelativePath(menuFilePath));
                            baseItem = GetOrCreateMenuItem(itemPath, baseMenu, ModItemType.Mod, menuFilePath);
                        }
                    }

                    if (baseItem == null)
                    {
                        continue;
                    }

                    foreach (var menu in variationMenuList)
                    {
                        if (menu == baseItem.menu)
                        {
                            continue;
                        }

                        baseItem.AddMenu(menu);
                    }
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
        }

        public static void SortItemChildren(ITileViewContent item)
        {
            if (item.children == null)
            {
                return;
            }

            item.children.Sort(CompareItem);
            NotifyTreeChanged();

            foreach (var child in item.children)
            {
                if (child.isDir)
                {
                    SortItemChildren(child);
                }
            }
        }

        public void SortAllItems()
        {
            foreach (var child in rootItem.children)
            {
                if (child == historyRootItem)
                {
                    continue;
                }

                SortItemChildren(child);
            }
        }

        public static int CompareItem(ITileViewContent a, ITileViewContent b)
        {
            if (config.itemSortType == ItemSortType.DefaultAsc ||
                config.itemSortType == ItemSortType.NameAsc ||
                config.itemSortType == ItemSortType.LastWriteAtAsc)
            {
                return _CompareItem(a, b);
            }
            return _CompareItem(b, a);
        }

        private static int _CompareItem(ITileViewContent a, ITileViewContent b)
        {
            if (a.isDir && !b.isDir)
            {
                return -1;
            }

            if (!a.isDir && b.isDir)
            {
                return 1;
            }

            var aItem = a as ModItemBase;
            var bItem = b as ModItemBase;

            if (config.itemSortType == ItemSortType.LastWriteAtAsc ||
                config.itemSortType == ItemSortType.LastWriteAtDesc)
            {
                if (aItem.lastWriteAt != bItem.lastWriteAt)
                {
                    return aItem.lastWriteAt.CompareTo(bItem.lastWriteAt);
                }
            }

            if (config.itemSortType == ItemSortType.NameAsc ||
                config.itemSortType == ItemSortType.NameDesc)
            {
                if (aItem.name != bItem.name)
                {
                    return string.Compare(aItem.name, bItem.name, StringComparison.Ordinal);
                }
            }

            if (aItem.maidPartType != bItem.maidPartType)
            {
                return aItem.maidPartType.CompareTo(bItem.maidPartType);
            }

            if (aItem.priority != bItem.priority)
            {
                return aItem.priority.CompareTo(bItem.priority);
            }

            if (aItem.name != bItem.name)
            {
                return string.Compare(a.name, b.name, StringComparison.Ordinal);
            }

            return string.Compare(aItem.itemName, bItem.itemName, StringComparison.Ordinal);
        }

        private static int CompareMenu(MenuInfo a, MenuInfo b)
        {
            if (a.maidPartType != b.maidPartType)
            {
                return a.maidPartType.CompareTo(b.maidPartType);
            }

            if (a.priority != b.priority)
            {
                return a.priority.CompareTo(b.priority);
            }

            return string.Compare(a.name, b.name, StringComparison.Ordinal);
        }

        public DirItem searchTargetDirItem = null;
        public string searchPattern = string.Empty;
        private List<ITileViewContent> _searchTempItems = new List<ITileViewContent>(menuCapacity);

        public void UpdateSearchItems(DirItem targetDirItem = null)
        {
            MTEUtils.LogDebug("[ModMenuItemManager] UpdateSearchItems");

            if (targetDirItem != null && targetDirItem != searchRootItem)
            {
                searchTargetDirItem = targetDirItem;
            }

            if (searchTargetDirItem == null || string.IsNullOrEmpty(searchPattern))
            {
                return;
            }

            searchRootItem.RemoveAllChildren();
            _searchTempItems.Clear();

            searchTargetDirItem.GetAllChildren(_searchTempItems);

            var patternStr = Regex.Replace(searchPattern, ".", new MatchEvaluator(WildCardMatchEvaluator));
            var pattern = new Regex(patternStr, RegexOptions.IgnoreCase | RegexOptions.Compiled);

            foreach (ModItemBase item in _searchTempItems)
            {
                if (item != null && item.IsMatch(pattern))
                {
                    searchRootItem.AddChild(item);
                }
            }

            SortItemChildren(searchRootItem);
        }

        public void UpdateFavoriteItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] UpdateFavoriteItems");

            favoriteRootItem.RemoveAllChildren();

            foreach (var itemPath in config.favoriteItemPathSet)
            {
                var item = GetItemByPath<ModItemBase>(itemPath);
                if (item == null)
                {
                    continue;
                }

                favoriteRootItem.AddChild(item);
            }

            SortItemChildren(favoriteRootItem);
        }

        public void UpdateHistoryItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] UpdateHistoryItems");

            historyRootItem.RemoveAllChildren();

            foreach (var itemPath in itemHistoryManager.itemPaths)
            {
                var item = GetItemByPath<ModItemBase>(itemPath);
                if (item == null)
                {
                    continue;
                }

                historyRootItem.AddChild(item);
            }
        }

        private List<ITileViewContent> _modelTempItems = new List<ITileViewContent>(16);

        public void UpdateModelItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] UpdateModelItems");

            try
            {
                var modelList = modelPlacerManager.modelList;
                foreach (var model in modelList)
                {
                    UpdateModelItem(model);
                }

                _modelTempItems.Clear();
                _modelTempItems.AddRange(modelRootItem.children);

                foreach (var content in _modelTempItems)
                {
                    var item = content as ModItemBase;
                    var modelItem = item as IModelItem;
                    if (modelItem != null && !modelList.Contains(modelItem.model))
                    {
                        RemoveItem(item);
                    }
                }

                SortItemChildren(modelRootItem);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private string GetModelItemName(StudioModelStatWrapper model)
        {
            return "model_" + model.name;
        }

        public void UpdateModelItem(StudioModelStatWrapper model)
        {
            if (model.isDirectory) return;
            try
            {
                var itemName = GetModelItemName(model);
                var itemPath = MTEUtils.CombinePaths(ModelDirName, itemName);
                var fileName = model.infoWrapper?.fileName;

                if (IsPrefabModel(model))
                {
                    GetOrCreateModelBgObjectItem(itemPath, fileName, model);
                    return;
                }

                var menu = GetMenu(fileName);
                if (menu == null)
                {
                    var item = GetItemByPath<MenuItem>(itemPath);
                    RemoveItem(item);
                    return;
                }

                GetOrCreateModelMenuItem(itemPath, menu, model, ModItemType.Model);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private DirItem GetOrCreateDirItem(string dirPath)
        {
            if (string.IsNullOrEmpty(dirPath))
            {
                return rootItem;
            }

            var parentItem = GetItemByPath<DirItem>(dirPath);
            if (parentItem != null)
            {
                return parentItem;
            }

            parentItem = rootItem;

            var dirNames = dirPath.Split(Path.DirectorySeparatorChar);
            for (int i = 0; i < dirNames.Length; i++)
            {
                var itemName = dirNames[i];
                if (string.IsNullOrEmpty(itemName))
                {
                    continue;
                }
                if (itemName[0] == '.')
                {
                    return null;
                }

                var itemPath = itemName;
                if (!string.IsNullOrEmpty(parentItem.itemPath))
                {
                    itemPath = Path.Combine(parentItem.itemPath, itemName);
                }

                var item = GetItemByPath<DirItem>(itemPath);
                if (item == null)
                {
                    var name = itemName;

                    var fullPath = GetDirFullPath(itemPath);
                    if (!Directory.Exists(fullPath))
                    {
                        fullPath = null;
                    }

                    item = new DirItem
                    {
                        name = name,
                        maidPartType = itemName.ToMaidPartType(),
                        itemType = ModItemType.Dir,
                        itemName = itemName,
                        itemPath = itemPath,
                        fullPath = fullPath,
                        children = new List<ITileViewContent>(16),
                    };
                    parentItem.AddChild(item);
                    _itemPathMap[itemPath] = item;
                }

                parentItem = item;
            }

            return parentItem;
        }
        
        private MenuItem GetOrCreateMenuItem(
            string itemPath,
            MenuInfo menu,
            ModItemType itemType,
            string menuFilePath = null)
        {
            if (menu == null)
            {
                return null;
            }

            var item = GetItemByPath<MenuItem>(itemPath);
            if (item != null)
            {
                item.menu = menu;
                return item;
            }

            var parentPath = Path.GetDirectoryName(itemPath);
            var parentItem = GetOrCreateDirItem(parentPath);
            if (parentItem == null)
            {
                MTEUtils.LogWarning("親ディレクトリが見つかりません。" + parentPath);
                return null;
            }

            var itemName = Path.GetFileName(itemPath);

            item = new MenuItem
            {
                itemType = itemType,
                itemName = itemName,
                itemPath = itemPath,
                menu = menu,
                fullPath = menuFilePath,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            _itemNameMap[itemName] = item;

            return item;
        }

        private static void SetItemName(ModItemBase item, string name)
        {
            if (item.name == name)
            {
                return;
            }

            item.name = name;
            item.nameHeight = -1f;
        }

        private ModelMenuItem GetOrCreateModelMenuItem(
            string itemPath,
            MenuInfo menu,
            StudioModelStatWrapper model,
            ModItemType itemType)
        {
            if (menu == null)
            {
                return null;
            }

            var name = GetModelDisplayName(model);

            var item = GetItemByPath<ModelMenuItem>(itemPath);
            if (item != null)
            {
                item.menu = menu;
                item.model = model;
                SetItemName(item, name);
                return item;
            }

            var parentPath = Path.GetDirectoryName(itemPath);
            var parentItem = GetOrCreateDirItem(parentPath);
            if (parentItem == null)
            {
                MTEUtils.LogWarning("親ディレクトリが見つかりません。" + parentPath);
                return null;
            }

            var itemName = Path.GetFileName(itemPath);

            item = new ModelMenuItem
            {
                menu = menu,
                model = model,
                name = name,
                itemType = itemType,
                itemName = itemName,
                itemPath = itemPath,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            _itemNameMap[itemName] = item;

            return item;
        }

        private ModelBgObjectItem GetOrCreateModelBgObjectItem(
            string itemPath,
            string fileName,
            StudioModelStatWrapper model)
        {
            var info = GetBgObjectInfo(fileName);
            var name = GetModelDisplayName(model);

            var item = GetItemByPath<ModelBgObjectItem>(itemPath);
            if (item != null)
            {
                item.info = info;
                item.model = model;
                SetItemName(item, name);
                return item;
            }

            var parentPath = Path.GetDirectoryName(itemPath);
            var parentItem = GetOrCreateDirItem(parentPath);
            if (parentItem == null)
            {
                MTEUtils.LogWarning("親ディレクトリが見つかりません。" + parentPath);
                return null;
            }

            var itemName = Path.GetFileName(itemPath);

            item = new ModelBgObjectItem
            {
                name = name,
                itemName = itemName,
                itemPath = itemPath,
                itemType = ModItemType.Model,
                info = info,
                model = model,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            _itemNameMap[itemName] = item;

            return item;
        }

        private BgObjectItem GetOrCreateBgObjectItem(string itemPath, BgObjectInfo info)
        {
            if (string.IsNullOrEmpty(itemPath) || info == null)
            {
                return null;
            }

            var item = GetItemByPath<BgObjectItem>(itemPath);
            if (item != null)
            {
                item.info = info;
                item.name = info.name;
                item.fullPath = info.neiPath;
                return item;
            }

            var parentPath = Path.GetDirectoryName(itemPath);
            var parentItem = GetOrCreateDirItem(parentPath);
            if (parentItem == null)
            {
                MTEUtils.LogWarning("親ディレクトリが見つかりません。" + parentPath);
                return null;
            }

            var itemName = Path.GetFileName(itemPath);

            item = new BgObjectItem
            {
                name = info.name,
                itemName = itemName,
                itemPath = itemPath,
                itemType = ModItemType.BgObject,
                fullPath = info.neiPath,
                info = info,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            _itemNameMap[itemName] = item;

            return item;
        }

        private long GetLastWriteAt(string path)
        {
            return File.GetLastWriteTime(path).Ticks;
        }

        private string GetModRelativePath(string filePath)
        {
            foreach (var root in modFileIndex.Roots)
            {
                if (!filePath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var relativePath = GetRelativePath(root, filePath);
                if (string.Equals(root, ModDirPath, StringComparison.OrdinalIgnoreCase))
                {
                    return relativePath;
                }
                return Path.Combine(Path.GetFileName(root), relativePath);
            }
            return GetRelativePath(ModDirPath, filePath);
        }

        private string GetDirFullPath(string itemPath)
        {
            if (modFileIndex != null)
            {
                foreach (var root in modFileIndex.Roots)
                {
                    if (string.Equals(root, ModDirPath, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var rootItemPath = Path.Combine(ModDirName, Path.GetFileName(root));
                    if (string.Equals(itemPath, rootItemPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return root;
                    }
                    if (itemPath.StartsWith(rootItemPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        return Path.Combine(root, itemPath.Substring(rootItemPath.Length + 1));
                    }
                }
            }
            return Path.Combine(BepInEx.Paths.GameRootPath, itemPath);
        }

        private string GetRelativePath(string basePath, string fullPath)
        {
            if (basePath.EndsWith(Path.DirectorySeparatorChar.ToString()))
            {
                basePath = basePath.Substring(0, basePath.Length - 1);
            }

            if (fullPath.StartsWith(basePath))
            {
                return fullPath.Substring(basePath.Length + 1);
            }

            return fullPath;
        }

        public void RemoveItem(ModItemBase item)
        {
            if (item == null)
            {
                return;
            }

            if (item.children != null)
            {
                var children = item.children.ToList();
                foreach (var child in children)
                {
                    RemoveItem(child as ModItemBase);
                }

                item.children.Clear();
            }

            item.RemoveFromParent();
            ModItemBase namedItem;
            if (_itemNameMap.TryGetValue(item.itemName, out namedItem) && namedItem == item)
            {
                _itemNameMap.Remove(item.itemName);
            }
            _itemPathMap.Remove(item.itemPath);
        }

        public void RemoveItemChildren(ModItemBase item)
        {
            if (item == null || item.children == null)
            {
                return;
            }

            var children = item.children.ToList();
            foreach (var child in children)
            {
                RemoveItem(child as ModItemBase);
            }
        }

        public void ResetFlatView()
        {
            foreach (var item in _itemPathMap.Values)
            {
                if (!item.isDir)
                {
                    continue;
                }

                var dirItem = item as DirItem;
                if (dirItem == null)
                {
                    continue;
                }

                dirItem.ResetFlatView();
            }
        }

        public override void OnChangedSceneLevel(Scene scene, LoadSceneMode sceneMode)
        {
            modelPlacerManager.DeleteAllSelfModels();
            UpdateModelItems();
            SelfModelPlacer.instance.OnSceneLoaded(scene.name);

            if (plugin.isEnable)
            {
                return;
            }

            if (_menuMap.Count > 0 && !isLoading)
            {
                ResetItems();
            }
        }
    }
}
