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

namespace COM3D2.ModItemExplorer.Plugin
{
    public class ModItemManager : ManagerBase
    {
        public static readonly string OfficialDirName = "Official";
        public static readonly string ModDirName = "Mod";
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
            fullPath = Path.Combine(UTY.gameProjectPath, ModDirName),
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
        public int officialMenuLoadedIndex { get; private set; }
        public int officialMenuTotalCount { get; private set; }
        public int modMenuLoadedIndex { get; private set; }
        public int modMenuTotalCount { get; private set; }
        public Maid currentMaid { get; private set; }

        public enum LoadState
        {
            None,
            LoadOfficialNameCsv,
            LoadOfficialMenuItems,
            LoadOfficialBgObjectItems,
            LoadOfficialMyRoomObjectItems,
            LoadOfficialHandItems,
            LoadModItems,
            LoadModBgObjectItems,
            CollectVariationMenu,
        }

        public LoadState loadState { get; private set; }

        private static int _treeVersion = 0;

        /// <summary>
        /// アイテムツリーの子の増減・並べ替えのたびに増える。ロード中はワーカーからも増えるため Interlocked で扱う
        /// </summary>
        public static int treeVersion => Thread.VolatileRead(ref _treeVersion);

        public static void NotifyTreeChanged()
        {
            Interlocked.Increment(ref _treeVersion);
        }

        public static readonly int menuCapacity = 1024 * 16;

        private Dictionary<string, MenuInfo> _menuMap = new Dictionary<string, MenuInfo>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, ModItemBase> _itemPathMap = new Dictionary<string, ModItemBase>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, ModItemBase> _itemNameMap = new Dictionary<string, ModItemBase>(menuCapacity, StringComparer.OrdinalIgnoreCase);
        private List<string> _officialMenuFileNameList = new List<string>(menuCapacity);
        private Dictionary<int, string> _variationMenuPathMap = new Dictionary<int, string>(menuCapacity); // rid -> path
        private Dictionary<string, List<MenuInfo>> _variationMenuMap = new Dictionary<string, List<MenuInfo>>(1024);

        /// <summary>アセットバンドル名 -> 背景オブジェクト情報。配置中アイテムの表示名解決に使う</summary>
        private Dictionary<string, BgObjectInfo> _bgObjectInfoMap = new Dictionary<string, BgObjectInfo>(64, StringComparer.OrdinalIgnoreCase);

        /// <summary>公式背景オブジェクトの配置名 (officialAssetName) -> 情報。配置中アイテムの表示名解決に使う</summary>
        private Dictionary<string, BgObjectInfo> _officialBgObjectInfoMap = new Dictionary<string, BgObjectInfo>(512, StringComparer.OrdinalIgnoreCase);

        /// <summary>マイルームオブジェクトの配置名 (MYR_&lt;id&gt;) -> 情報。配置中アイテムの表示名解決に使う</summary>
        private Dictionary<string, BgObjectInfo> _myRoomObjectInfoMap = new Dictionary<string, BgObjectInfo>(512, StringComparer.OrdinalIgnoreCase);

        /// <summary>公式背景オブジェクトを置く Official 直下のフォルダ名</summary>
        public static readonly string OfficialBgObjectDirName = "背景オブジェクト";

        /// <summary>マイルームカスタムの配置物を置く Official 直下のフォルダ名</summary>
        public static readonly string OfficialMyRoomObjectDirName = "マイルームオブジェクト";

        /// <summary>ハンドアイテムを置く Official 直下のフォルダ名</summary>
        public static readonly string OfficialHandItemDirName = "ハンドアイテム";

        public static Config config => ConfigManager.instance.config;

        private ModItemManager()
        {
        }

        public override void Init()
        {
            rootItem.AddChild(officialRootItem);
            rootItem.AddChild(modRootItem);
            rootItem.AddChild(modelRootItem);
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
            officialMenuLoadedIndex = 0;
            officialMenuTotalCount = 0;
            modMenuLoadedIndex = 0;
            modMenuTotalCount = 0;

            _officialMenuFileNameList.Clear();
            _variationMenuPathMap.Clear();
            _variationMenuMap.Clear();

            // MenuDataBaseは非同期構築のため、完了前に列挙すると公式アイテムを途中までしか登録できない
            MTEUtils.ExecuteAfterMenuDataBaseReady(() =>
            {
                try
                {
                    LoadOfficialMenuFileNameList();
                    OfficialBgObjectLoader.PrepareOnMainThread();
                    MyRoomObjectLoader.PrepareOnMainThread();
                }
                catch (Exception e)
                {
                    // ここで失敗するとisLoadingがtrueのまま固着し、以後の読み込みが一切できなくなる
                    MTEUtils.LogException(e);
                    isLoading = false;
                    return;
                }

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        if (reset)
                        {
                            _menuMap.Clear();
                            InitItemCache();
                        }
                        else if (rebuild)
                        {
                            InitItemCache();
                        }

                        LoadOfficialNameCsv();

                        if (_menuMap.Count == 0)
                        {
                            LoadMenuCache();
                        }

                        LoadOfficialMenuItems();
                        LoadOfficialBgObjectItems();
                        LoadOfficialMyRoomObjectItems();
                        LoadOfficialHandItems();
                        ValidateItemChildren(officialRootItem);
                        SortItemChildren(officialRootItem);

                        LoadModItems("*.menu");
                        LoadModItems("mod_*.mod");
                        LoadModBgObjectItems();
                        ValidateItemChildren(modRootItem);
                        SortItemChildren(modRootItem);

                        SaveMenuCache();

                        CollectVariationMenu();
                        UpdateSearchItems();
                        UpdateFavoriteItems();
                        UpdateHistoryItems();
                        ResetFlatView();

                        _officialMenuFileNameList.Clear();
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
            });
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

        /// <summary>選択履歴へ 1 件積み、一覧へ反映する</summary>
        private void AddItemHistory(ModItemBase item)
        {
            itemHistoryManager.Add(item.itemPath);
            UpdateHistoryItems();
        }

        public void CreateModel(ModItemBase item, string pluginName)
        {
            if (item == null || string.IsNullOrEmpty(pluginName))
            {
                return;
            }

            var created = false;
            if (item is BgObjectItem bgObjectItem)
            {
                created = CreateBgObjectModel(bgObjectItem, pluginName);
            }
            else if (item is MenuItem menuItem)
            {
                created = CreateMenuModel(menuItem, pluginName);
            }

            if (created)
            {
                AddItemHistory(item);
            }
        }

        /// <summary>
        /// 背景オブジェクトを配置する。配置まで到達した場合のみ true を返す。
        /// MTE / StudioMode の配置経路は .menu 名を渡す前提でアセットバンドルを扱えないため、
        /// 配置プラグインの選択に関わらず自前配置を使う
        /// </summary>
        private bool CreateBgObjectModel(BgObjectItem item, string pluginName)
        {
            if (item.info == null)
            {
                MTEUtils.LogWarning("背景オブジェクトの情報がありません。" + item.itemPath);
                return false;
            }

            try
            {
                if (pluginName != SelfModelPlacer.PluginName)
                {
                    MTEUtils.Log(
                        "背景オブジェクトは{0}に固定して配置します。(指定されたプラグイン: {1})",
                        SelfModelPlacer.PluginName, pluginName);
                }

                // マイルームも isOfficial だが、officialAssetName は prefab 名ではなく MYR_<id> なので先に分ける
                if (item.info.myRoomId != 0)
                {
                    // 失敗理由は CreateMyRoomObject 側でログ済み。履歴に積まないよう false を返す
                    if (modelPlacerManager.CreateMyRoomObject(item.info.myRoomId, 0, true) == null)
                    {
                        return false;
                    }
                }
                else if (item.info.isOfficial)
                {
                    modelPlacerManager.CreateOfficialBgObject(item.info.officialAssetName, 0, true);
                }
                else
                {
                    modelPlacerManager.CreateBgObject(item.info.assetBundleName, 0, true);
                }

                UpdateModelItems();
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                return false;
            }
        }

        /// <summary>モデルを配置する。配置まで到達した場合のみ true を返す</summary>
        private bool CreateMenuModel(MenuItem item, string pluginName)
        {
            try
            {
                var group = 0;
                var modelList = modelPlacerManager.modelList;
                var menu = item.variationMenu;

                if (menu == null)
                {
                    MTEUtils.LogWarning("Menuが見つかりません。" + item.itemPath);
                    return false;
                }

                foreach (var model in modelList)
                {
                    if (model.infoWrapper?.fileName == menu.fileName)
                    {
                        var nextGroup = model.group + 1;
                        if (nextGroup == 1) nextGroup = 2;
                        group = Mathf.Max(group, nextGroup);
                        break;
                    }
                }

                var fileName = menu.fileName;
                if (pluginName == "StudioMode")
                {
                    fileName = Path.GetFileNameWithoutExtension(fileName);
                }

                modelPlacerManager.CreateModel(
                    fileName,
                    fileName,
                    group,
                    pluginName,
                    true);

                UpdateModelItems();
                return true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                return false;
            }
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
                RemoveItem(item);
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
                // 一時ファイルに書き込み
                using (var binaryWriter = new BinaryWriter(File.Open(tempPath, FileMode.Create)))
                {
                    binaryWriter.Write(MenuInfo.CacheVersion);
                    foreach (var menu in _menuMap.Values)
                    {
                        menu?.Serialize(binaryWriter);
                    }
                }

                // 書き込みが成功したら、既存のファイルを置き換え
                if (File.Exists(PluginUtils.MenuCachePath))
                {
                    File.Delete(PluginUtils.MenuCachePath);
                }
                File.Move(tempPath, PluginUtils.MenuCachePath);
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);

                // エラー時は一時ファイルを削除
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

        private void LoadOfficialMenuFileNameList()
        {
            if (_officialMenuFileNameList.Count > 0)
            {
                return;
            }

            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialMenuFileNameList");

            var menuDataBase = GameMain.Instance.MenuDataBase;
            var menuCount = menuDataBase.GetDataSize();

            _officialMenuFileNameList.Capacity = menuCount;
            for (int i = 0; i < menuCount; i++)
            {
                menuDataBase.SetIndex(i);
                _officialMenuFileNameList.Add(menuDataBase.GetMenuFileName());
            }
        }

        private Dictionary<string, string> _officialNameMap = new Dictionary<string, string>(128, StringComparer.OrdinalIgnoreCase);

        private void LoadOfficialNameCsv()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialNameCsv");
            loadState = LoadState.LoadOfficialNameCsv;

            if (_officialNameMap.Count > 0)
            {
                return;
            }

            var path = PluginUtils.OfficialNameCsvPath;
            if (!File.Exists(path))
            {
                MTEUtils.LogWarning("CSVファイルが見つかりません path={0}", path);
                return;
            }

            try
            {
                _officialNameMap.Clear();

                using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read))
                using (StreamReader reader = new StreamReader(fileStream))
                {
                    bool isFirstLine = true;

                    while (!reader.EndOfStream)
                    {
                        string line = reader.ReadLine();
                        if (isFirstLine)
                        {
                            isFirstLine = false;
                            continue; // ヘッダー行をスキップ
                        }

                        if (string.IsNullOrEmpty(line))
                        {
                            continue; // 空行をスキップ
                        }

                        string[] values = line.Split(',');
                        if (values.Length < 2)
                        {
                            MTEUtils.LogWarning("CSVファイルの形式が不正です line={0}", line);
                            continue;
                        }

                        var key = values[0];
                        var name = values[1];

                        if (name == "")
                        {
                            continue; // 空行をスキップ
                        }

                        if (_officialNameMap.ContainsKey(key))
                        {
                            MTEUtils.LogWarning("keyが重複していたのでスキップ key={0}", key);
                            continue;
                        }

                        _officialNameMap[key] = name;
                    }
                }
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        private void LoadOfficialMenuItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialMenuItems");
            loadState = LoadState.LoadOfficialMenuItems;

            officialMenuTotalCount = _officialMenuFileNameList.Count;

            for (officialMenuLoadedIndex = 0; officialMenuLoadedIndex < officialMenuTotalCount; officialMenuLoadedIndex++)
            {
                try
                {
                    var menuFileName = _officialMenuFileNameList[officialMenuLoadedIndex];

                    var menu = GetOrLoadOfficialMenu(menuFileName);
                    if (menu == null)
                    {
                        MTEUtils.LogWarning("Menuのロードに失敗しました。" + menuFileName);
                        continue;
                    }

                    if (!IsVisibleMenu(menu))
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(menu.variationBaseFileName))
                    {
                        _variationMenuPathMap[menu.rid] = menuFileName;
                        _variationMenuMap.GetOrCreate(
                            menu.variationBaseFileName,
                            () => new List<MenuInfo>(8)).Add(menu);
                        continue;
                    }

                    var item = GetItemByName<MenuItem>(menuFileName);
                    if (item == null)
                    {
                        var itemPath = GetOfficialItemPath(menu);
                        item = GetOrCreateMenuItem(itemPath, menu, ModItemType.Official);
                    }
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

            if (menu.isOfficial)
            {
                if (string.IsNullOrEmpty(menu.iconName))
                {
                    return false;
                }

                if (!characterMgr.status.IsHavePartsItem(menu.fileName))
                {
                    return false;
                }
            }

            if (menu.fileName.EndsWith("_del.menu", StringComparison.Ordinal) ||
                menu.fileName.EndsWith("_del_folder.menu", StringComparison.Ordinal))
            {
                return false;
            }

            return true;
        }

        private string GetOfficialItemPath(MenuInfo menu)
        {
            if (config.groupOfficialItemsByMPN)
            {
                var partName = menu.maidPartType.ToName();
                return MTEUtils.CombinePaths(OfficialDirName, partName, menu.fileName);
            }
            return MTEUtils.CombinePaths(OfficialDirName, menu.path);
        }

        private string GetOfficialItemPath(PhotoMotionData motionData)
        {
            if (motionData.is_mod || motionData.is_mypose)
            {
                var fileName = Path.GetFileName(motionData.direct_file);
                return MTEUtils.CombinePaths(
                        OfficialDirName,
                        "motion",
                        "mypose",
                        fileName);
            }
            else
            {
                return MTEUtils.CombinePaths(
                        OfficialDirName,
                        "motion",
                        motionData.category,
                        motionData.direct_file);
            }
        }

        private void LoadModItems(string searchPattern)
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadItems {0}", searchPattern);
            loadState = LoadState.LoadModItems;

            string[] menuFilePaths = Directory.GetFiles(MTEUtils.ModDirPath, searchPattern, SearchOption.AllDirectories);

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

                    var itemPath = GetModItemPath(menu, GetRelativePath(MTEUtils.ModDirPath, menuFilePath));
                    GetOrCreateMenuItem(itemPath, menu, ModItemType.Mod, menuFilePath);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
        }

        private void LoadOfficialBgObjectItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialBgObjectItems");
            loadState = LoadState.LoadOfficialBgObjectItems;

            _officialBgObjectInfoMap = RegisterOfficialBgObjectItems(
                OfficialBgObjectDirName, OfficialBgObjectLoader.LoadAll());
        }

        private void LoadOfficialMyRoomObjectItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialMyRoomObjectItems");
            loadState = LoadState.LoadOfficialMyRoomObjectItems;

            _myRoomObjectInfoMap = RegisterOfficialBgObjectItems(
                OfficialMyRoomObjectDirName, MyRoomObjectLoader.LoadAll());
        }

        /// <summary>
        /// 公式の背景オブジェクト類を Official/&lt;dirName&gt;/&lt;カテゴリ&gt;/ に登録し、
        /// 配置名 (officialAssetName) -> 情報 の辞書を返す。
        /// 配置中一覧の描画 (メインスレッド) が GetBgObjectInfo で毎フレーム引くため、
        /// 呼び出し側は返った辞書を参照ごと差し替えること
        /// </summary>
        private Dictionary<string, BgObjectInfo> RegisterOfficialBgObjectItems(
            string dirName, List<BgObjectInfo> infoList)
        {
            var infoMap = new Dictionary<string, BgObjectInfo>(infoList.Count, StringComparer.OrdinalIgnoreCase);

            // 同一カテゴリ内で表示名が重複したときの逃がし先を決めるため、今回使った itemPath を覚えておく
            var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var info in infoList)
            {
                try
                {
                    infoMap[info.officialAssetName] = info;

                    var itemPath = MTEUtils.CombinePaths(OfficialDirName, dirName, info.category, info.name);
                    if (!usedPaths.Add(itemPath))
                    {
                        itemPath = MTEUtils.CombinePaths(
                            OfficialDirName, dirName, info.category,
                            info.name + "_" + info.officialAssetName);
                        usedPaths.Add(itemPath);
                    }

                    GetOrCreateBgObjectItem(itemPath, info);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }

            return infoMap;
        }

        private void LoadOfficialHandItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadOfficialHandItems");
            loadState = LoadState.LoadOfficialHandItems;

            foreach (var info in HandItemNeiLoader.LoadAll())
            {
                try
                {
                    // 公式 menu 一覧 (MenuDataBase) には載らないため個別に読む。
                    // 未所持パックなどで本体が無い行はここで落ちる (正常系なので警告しない)
                    var menu = GetOrLoadOfficialMenu(info.menuFileName);
                    if (menu == null)
                    {
                        MTEUtils.LogDebug("[ModMenuItemManager] ハンドアイテムのmenuがありません: " + info.menuFileName);
                        continue;
                    }

                    var itemPath = MTEUtils.CombinePaths(
                        OfficialDirName, OfficialHandItemDirName, info.category, info.menuFileName);
                    GetOrCreateHandMenuItem(itemPath, menu, info);
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }
        }

        private HandMenuItem GetOrCreateHandMenuItem(string itemPath, MenuInfo menu, HandItemInfo info)
        {
            var item = GetItemByPath<HandMenuItem>(itemPath);
            if (item != null)
            {
                item.menu = menu;
                item.handItemInfo = info;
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

            item = new HandMenuItem
            {
                itemType = ModItemType.Official,
                itemName = itemName,
                itemPath = itemPath,
                menu = menu,
                handItemInfo = info,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            // _itemNameMap には載せない。名前引きは着用中の通常装備 (strFileName) の解決に使われ、
            // 一時装備で持たせるハンドアイテムが引っかかると着用判定の意味が食い違う

            return item;
        }

        private void LoadModBgObjectItems()
        {
            MTEUtils.LogDebug("[ModMenuItemManager] LoadModBgObjectItems");
            loadState = LoadState.LoadModBgObjectItems;

            // 今回のロードで生き残った itemPath。取りこぼしを後で掃除するために覚えておく
            var alivePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var infoList = BgObjectNeiLoader.LoadAll();
            _bgObjectInfoMap.Clear();

            foreach (var info in infoList)
            {
                try
                {
                    _bgObjectInfoMap[info.assetBundleName] = info;

                    // nei と同じフォルダに展開する。既存の Mod ツリー(実フォルダ構造)と揃える
                    var relativeDir = Path.GetDirectoryName(
                        GetRelativePath(MTEUtils.ModDirPath, info.neiFilePath));
                    var itemPath = MTEUtils.CombinePaths(ModDirName, relativeDir, info.name);

                    // 同一フォルダで表示名が衝突すると後勝ちで消えてしまうため、
                    // 一意なアセットバンドル名を足して逃がす。
                    // 前回ロード分の BgObjectItem は自分自身なので衝突扱いにしないが、
                    // 今回のロードで既に使った itemPath なら別のバンドルとの衝突なので逃がす
                    var existing = GetItemByPath<ModItemBase>(itemPath);
                    if (existing != null &&
                        (!(existing is BgObjectItem) || alivePaths.Contains(itemPath)))
                    {
                        MTEUtils.LogWarning(
                            "背景オブジェクトの名前が重複しています。{0} ({1})",
                            info.name, info.assetBundleName);
                        itemPath = MTEUtils.CombinePaths(
                            ModDirName, relativeDir, info.name + "_" + info.assetBundleName);
                    }

                    if (GetOrCreateBgObjectItem(itemPath, info) != null)
                    {
                        alivePaths.Add(itemPath);
                    }
                }
                catch (Exception e)
                {
                    MTEUtils.LogException(e);
                }
            }

            RemoveStaleBgObjectItems(alivePaths);
        }

        /// <summary>
        /// 今回の nei に現れなかった背景オブジェクトのアイテムをツリーから消す。
        ///
        /// BgObjectItem の fullPath は nei ファイル自体を指すため、MOD 側が nei の行だけを
        /// 削除・リネームしても ValidateItemFile の File.Exists は通ってしまい、
        /// 旧アイテムがゴーストとしてツリーに残る。ここで明示的に掃除する
        /// </summary>
        private void RemoveStaleBgObjectItems(HashSet<string> alivePaths)
        {
            var staleItems = new List<ModItemBase>();
            foreach (var pair in _itemPathMap)
            {
                // 配置中の ModelBgObjectItem も BgObjectItem だが nei 由来ではないので対象外。
                // 公式は Mod の nei と無関係にロードされるため、ここで消してはいけない
                if (pair.Value.itemType == ModItemType.BgObject
                    && !(pair.Value is BgObjectItem bgItem && bgItem.info != null && bgItem.info.isOfficial)
                    && !alivePaths.Contains(pair.Key))
                {
                    staleItems.Add(pair.Value);
                }
            }

            foreach (var item in staleItems)
            {
                MTEUtils.LogDebug("[ModMenuItemManager] 背景オブジェクトを削除: " + item.itemPath);
                RemoveItem(item);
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
            string[] menuFilePaths = Directory.GetFiles(MTEUtils.ModDirPath, searchPattern, SearchOption.AllDirectories);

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

            // 拡張子がない場合は.menuとして扱う
            if (!menuFileName.EndsWith(".menu", StringComparison.OrdinalIgnoreCase) &&
                !menuFileName.EndsWith(".mod", StringComparison.OrdinalIgnoreCase))
            {
                menuFileName += ".menu";
            }

            return _menuMap.GetOrDefault(menuFileName);
        }

        /// <summary>
        /// 配置データのファイル名から背景オブジェクトの情報を引く。
        /// Mod は .asset_bg のファイル名、公式は拡張子なしの prefab / アセットバンドル名、
        /// マイルームは MYR_&lt;id&gt; で引く。
        /// 該当しない、または一覧から消えている場合は null
        /// </summary>
        public BgObjectInfo GetBgObjectInfo(string fileName)
        {
            if (SelfModelPlacer.IsBgObjectFileName(fileName))
            {
                return _bgObjectInfoMap.GetOrDefault(Path.GetFileNameWithoutExtension(fileName));
            }

            var placementType = SelfModelPlacer.ResolvePlacementType(fileName);
            if (placementType == ModelPlacementType.MyRoom)
            {
                return _myRoomObjectInfoMap.GetOrDefault(fileName);
            }
            if (placementType == ModelPlacementType.Prefab)
            {
                return _officialBgObjectInfoMap.GetOrDefault(fileName);
            }

            return null;
        }

        /// <summary>背景オブジェクト (Mod / 公式) として配置中一覧に出すファイル名か</summary>
        private bool IsBgObjectModelFileName(string fileName)
        {
            return SelfModelPlacer.IsBgObjectFileName(fileName) || GetBgObjectInfo(fileName) != null;
        }

        /// <summary>
        /// 配置中モデルの表示名。menu 由来なら menu 名、背景オブジェクトなら nei の名前。
        /// StudioModelStatWrapper.displayName は GameObject 名 (menu/アセットバンドルのファイル名) の
        /// 使い回しで人間向けではないため、解決規則をここに集約して呼び出し側で共有する。
        /// どちらも引けない場合は null を返し、フォールバックは呼び出し側に任せる
        /// </summary>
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

        /// <summary>
        /// 一覧表示用のモデル名。GetModelBaseName の結果に同一アイテムの連番を付与し、
        /// 解決できない場合は displayName (ファイル名ベース、連番込み) にフォールバックする
        /// </summary>
        public string GetModelDisplayName(StudioModelStatWrapper model)
        {
            if (model == null)
            {
                return null;
            }

            var baseName = GetModelBaseName(model);
            if (string.IsNullOrEmpty(baseName))
            {
                return model.displayName;
            }

            return model.group == 0 ? baseName : baseName + " (" + model.group + ")";
        }

        /// <summary>
        /// 配置中モデルのサムネ。背景オブジェクトは menu を持たないため、
        /// アイテム一覧 (BgObjectItem.thum) と同じくサムネイル (マイルームのみ) か共通アイコンを出す
        /// </summary>
        public Texture2D GetModelThum(StudioModelStatWrapper model)
        {
            var fileName = model?.infoWrapper?.fileName;

            var menu = GetMenu(fileName);
            if (menu != null)
            {
                var thum = TextureManager.instance.GetTexture(menu.iconName, menu.iconData);
                if (thum != null)
                {
                    return thum;
                }
            }

            if (IsBgObjectModelFileName(fileName))
            {
                var thumbnailFileName = GetBgObjectInfo(fileName)?.thumbnailFileName;
                if (!string.IsNullOrEmpty(thumbnailFileName))
                {
                    var thumbnail = TextureManager.instance.GetTexture(thumbnailFileName);
                    if (thumbnail != null)
                    {
                        return thumbnail;
                    }
                }
                return PluginInfo.BgObjectIconTexture;
            }

            return null;
        }

        private MenuInfo GetOrLoadOfficialMenu(string menuFileName)
        {
            var menu = GetMenu(menuFileName);
            if (menu != null)
            {
                return menu;
            }

            menu = ModMenuLoader.LoadDirect(menuFileName, isOfficial: true);

            if (menu != null)
            {
                _menuMap[menuFileName] = menu;
            }
            return menu;
        }

        private MenuInfo GetOrLoadModMenu(string menuFilePath, long lastWriteAt)
        {
            var menuFileName = Path.GetFileName(menuFilePath);
            var menu = GetMenu(menuFileName);
            if (menu != null && menu.lastWriteAt == lastWriteAt)
            {
                return menu;
            }

            menu = ModMenuLoader.LoadDirect(menuFileName, menuFilePath, isOfficial: false);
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

                    // バリエーション元がない場合、最初のメニューをベースとして表示
                    if (baseItem == null)
                    {
                        var baseMenu = variationMenuList[0];
                        if (baseMenu.isOfficial)
                        {
                            MTEUtils.LogWarning("バリエーション元が見つかりません。" + baseFileName);
                            continue;
                        }

                        if (_variationMenuPathMap.TryGetValue(baseMenu.rid, out var menuFilePath))
                        {
                            MTEUtils.LogDebug("バリエーション元として表示: {0} {1}", baseMenu.name, baseMenu.fileName);
                            var itemPath = GetModItemPath(baseMenu, GetRelativePath(MTEUtils.ModDirPath, menuFilePath));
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
                // 履歴は新しい順が意味を持つため、ソート順の変更を反映しない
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

        /// <summary>
        /// 選択履歴の一覧を作り直す。新しい順を保つためソートはしない。
        /// MODの削除などで解決できないパスは表示から外すだけで、履歴自体は残す
        /// </summary>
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
            try
            {
                var itemName = GetModelItemName(model);
                var itemPath = MTEUtils.CombinePaths(ModelDirName, itemName);
                var fileName = model.infoWrapper?.fileName;

                // 背景オブジェクト (Mod / 公式) は menu を持たないため、ファイル名で見分けて別経路で作る
                if (IsBgObjectModelFileName(fileName))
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
                    return null; // .で始まるディレクトリは無視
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
                    var searchName = name.Replace("menu_", "")
                                            .Replace("parts_", "")
                                            .Replace("_2", "");
                    if (!_officialNameMap.TryGetValue(searchName, out name))
                    {
                        searchName = searchName.Replace("dlc", "");
                        if (!_officialNameMap.TryGetValue(searchName, out name))
                        {
                            name = itemName;
                        }
                    }

                    var fullPath = Path.Combine(UTY.gameProjectPath, itemPath);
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

        private RefMenuItem GetOrCreateRefMenuItem(
            string itemPath,
            MenuItem sourceItem,
            ModItemType itemType)
        {
            if (sourceItem == null)
            {
                return null;
            }

            var item = GetItemByPath<RefMenuItem>(itemPath);
            if (item != null)
            {
                item.sourceItem = sourceItem;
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

            item = new RefMenuItem
            {
                sourceItem = sourceItem,
                itemType = itemType,
                itemName = itemName,
                itemPath = itemPath,
            };

            parentItem.AddChild(item);
            _itemPathMap[itemPath] = item;
            _itemNameMap[itemName] = item;

            return item;
        }

        /// <summary>
        /// 既存アイテムの表示名を差し替える。名前が変わると折り返し行数も変わるため、
        /// 描画側が持つ高さのキャッシュ (nameHeight) も作り直させる
        /// </summary>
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

        /// <summary>
        /// 配置中の背景オブジェクトのアイテムを取得、なければ作る。
        /// 表示名は GetModelDisplayName に任せるため、nei から情報が消えても
        /// アセットバンドル名ベースの名前で残る
        /// </summary>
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
                // nei の再読み込みで情報が付いたり消えたりするため、表示名も追従させる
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
                // ValidateItemFile が File.Exists で生存確認するため、
                // フォルダではなく nei ファイル自体のパスを入れる
                fullPath = info.neiFilePath,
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

            //MTEUtils.LogDebug("[ModMenuItemManager] RemoveItem itemPath={0} itemName={1}", item.itemPath, item.itemName);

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
            // 名前引きに載せないアイテム (HandMenuItem) もあるため、同名の別アイテムを巻き込まないよう自分のときだけ消す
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
            // シーンをまたぐと配置モデルは無効になるため、UIの表示状態に関わらず自前配置分を破棄する
            modelPlacerManager.DeleteAllSelfModels();
            UpdateModelItems();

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
