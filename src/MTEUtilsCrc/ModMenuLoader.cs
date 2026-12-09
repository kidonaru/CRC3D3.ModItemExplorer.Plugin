using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CRC3D3.ModItemExplorer.Plugin;

namespace COM3D2.MotionTimelineEditor
{
    public class MenuInfo
    {
        public static int CacheVersion = 7;

        public string fileName;
        /// <summary>読んだ .menu のフルパス</summary>
        public string filePath;
        public string path;
        public int rid;
        public string name;
        public string setumei;
        public MaidPartType maidPartType = MaidPartType.null_mpn;
        public string iconName;
        public byte[] iconData = new byte[0];
        public float priority;
        public string modelFileName;
        // セット系メニューが参照する子メニュー名（セット系以外はnull）
        public List<string> setItemMenuNames;
        public MaidPartType colorSetMaidPartType = MaidPartType.null_mpn;
        public string colorSetMenuName;
        public string variationBaseFileName;
        public string modBaseFileName;
        public long lastWriteAt;
        public bool isHidden;
        public bool isMan;

        private MPN _mpn = MPN.null_mpn;
        public MPN mpn
        {
            get
            {
                if (_mpn == MPN.null_mpn)
                {
                    _mpn = maidPartType.ToMPN();
                }
                return _mpn;
            }
        }

        private MPN _colorSetMPN = MPN.null_mpn;
        public MPN colorSetMPN
        {
            get
            {
                if (_colorSetMPN == MPN.null_mpn)
                {
                    _colorSetMPN = colorSetMaidPartType.ToMPN();
                }
                return _colorSetMPN;
            }
        }

        public static MenuInfo Deserialize(BinaryReader binaryReader)
        {
            return new MenuInfo
            {
                fileName = binaryReader.ReadNullableString(),
                filePath = binaryReader.ReadNullableString(),
                path = binaryReader.ReadNullableString(),
                rid = binaryReader.ReadInt32(),
                name = binaryReader.ReadNullableString(),
                setumei = binaryReader.ReadNullableString(),
                maidPartType = (MaidPartType)binaryReader.ReadInt32(),
                iconName = binaryReader.ReadNullableString(),
                iconData = binaryReader.ReadBytes(binaryReader.ReadInt32()),
                priority = binaryReader.ReadSingle(),
                modelFileName = binaryReader.ReadNullableString(),
                setItemMenuNames = DeserializeSetItemMenuNames(binaryReader),
                colorSetMaidPartType = (MaidPartType)binaryReader.ReadInt32(),
                colorSetMenuName = binaryReader.ReadNullableString(),
                variationBaseFileName = binaryReader.ReadNullableString(),
                modBaseFileName = binaryReader.ReadNullableString(),
                lastWriteAt = binaryReader.ReadInt64(),
                isHidden = binaryReader.ReadBoolean(),
                isMan = binaryReader.ReadBoolean(),
            };
        }

        private static List<string> DeserializeSetItemMenuNames(BinaryReader binaryReader)
        {
            var count = binaryReader.ReadInt32();
            if (count == 0)
            {
                return null;
            }

            var menuNames = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                menuNames.Add(binaryReader.ReadNullableString());
            }
            return menuNames;
        }

        public void Serialize(BinaryWriter binaryWriter)
        {
            binaryWriter.WriteNullableString(fileName);
            binaryWriter.WriteNullableString(filePath);
            binaryWriter.WriteNullableString(path);
            binaryWriter.Write(rid);
            binaryWriter.WriteNullableString(name);
            binaryWriter.WriteNullableString(setumei);
            binaryWriter.Write((int)maidPartType);
            binaryWriter.WriteNullableString(iconName);
            binaryWriter.Write(iconData.Length);
            binaryWriter.Write(iconData);
            binaryWriter.Write(priority);
            binaryWriter.WriteNullableString(modelFileName);
            binaryWriter.Write(setItemMenuNames != null ? setItemMenuNames.Count : 0);
            if (setItemMenuNames != null)
            {
                foreach (var menuName in setItemMenuNames)
                {
                    binaryWriter.WriteNullableString(menuName);
                }
            }
            binaryWriter.Write((int)colorSetMaidPartType);
            binaryWriter.WriteNullableString(colorSetMenuName);
            binaryWriter.WriteNullableString(variationBaseFileName);
            binaryWriter.WriteNullableString(modBaseFileName);
            binaryWriter.Write(lastWriteAt);
            binaryWriter.Write(isHidden);
            binaryWriter.Write(isMan);
        }

        public void Dump()
        {
            MTEUtils.LogDebug("fileName: {0}", fileName);
            MTEUtils.LogDebug("filePath: {0}", filePath);
            MTEUtils.LogDebug("path: {0}", path);
            MTEUtils.LogDebug("rid: {0}", rid);
            MTEUtils.LogDebug("name: {0}", name);
            MTEUtils.LogDebug("setumei: {0}", setumei);
            MTEUtils.LogDebug("mpn: {0}", maidPartType);
            MTEUtils.LogDebug("iconName: {0}", iconName);
            MTEUtils.LogDebug("iconData: {0}", iconData.Length);
            MTEUtils.LogDebug("priority: {0}", priority);
            MTEUtils.LogDebug("modelFileName: {0}", modelFileName);
            MTEUtils.LogDebug("setItemMenuNames: {0}", setItemMenuNames != null ? string.Join(", ", setItemMenuNames.ToArray()) : "");
            MTEUtils.LogDebug("colorSetMPN: {0}", colorSetMaidPartType);
            MTEUtils.LogDebug("colorSetMenuName: {0}", colorSetMenuName);
            MTEUtils.LogDebug("variationBaseFileName: {0}", variationBaseFileName);
            MTEUtils.LogDebug("modBaseFileName: {0}", modBaseFileName);
            MTEUtils.LogDebug("lastWriteAt: {0}", lastWriteAt);
            MTEUtils.LogDebug("isHidden: {0}", isHidden);
            MTEUtils.LogDebug("isMan: {0}", isMan);
        }
    }

    public static class ModMenuLoader
    {
        private static readonly Regex _variationRegex = new Regex("_z\\d{1,4}", RegexOptions.Compiled);

        /// <summary>.menu をフルパスから読む。読めなければ null</summary>
        public static MenuInfo LoadDirect(string menuFileName, string menuFilePath)
        {
            MTEUtils.LogDebug("LoadDirect: {0}", menuFileName);

            try
            {
                byte[] buffer = File.ReadAllBytes(menuFilePath);

                var menu = new MenuInfo
                {
                    fileName = menuFileName.ToLower(),
                    filePath = menuFilePath,
                    rid = menuFileName.GetHashCode(),
                };

                using (var reader = new BinaryReader(new MemoryStream(buffer), Encoding.UTF8))
                {
                    if (!(reader.ReadString() == "CM3D2_MENU"))
                    {
                        return null;
                    }
                    reader.ReadInt32();
                    menu.path = reader.ReadString();
                    menu.name = reader.ReadString();
                    reader.ReadString();
                    reader.ReadString();
                    reader.ReadInt32();

                    for (;;)
                    {
                        byte b = reader.ReadByte();
                        string text = string.Empty;
                        if (b == 0)
                        {
                            break;
                        }
                        for (int i = 0; i < (int)b; i++)
                        {
                            text = text + "\"" + reader.ReadString() + "\"";
                        }
                        if (!string.IsNullOrEmpty(text))
                        {
                            string stringCom = MenuParser.GetStringCom(text);
                            string[] stringList = MenuParser.GetStringList(text);
                            if (stringCom == "end")
                            {
                                break;
                            }

                            if (stringCom == "name")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.name = stringList[1];
                                }
                            }
                            else if (stringCom == "setumei")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.setumei = stringList[1];
                                }
                            }
                            else if (stringCom == "category")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.maidPartType = stringList[1].ToMaidPartType();
                                }
                            }
                            else if (stringCom == "icons" || stringCom == "icon")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.iconName = stringList[1];
                                }
                            }
                            else if (stringCom == "priority")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.priority = float.Parse(stringList[1]);
                                }
                            }
                            else if (stringCom == "additem")
                            {
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.modelFileName = stringList[1];
                                }
                            }
                            else if (stringCom == "アイテム")
                            {
                                // セット系メニューは子メニューを列挙する
                                if (stringList.Length > 1 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    if (menu.setItemMenuNames == null)
                                    {
                                        menu.setItemMenuNames = new List<string>();
                                    }
                                    menu.setItemMenuNames.Add(stringList[1].ToLower());
                                }
                            }
                            else if (stringCom == "color_set")
                            {
                                if (stringList.Length > 2 && !string.IsNullOrEmpty(stringList[1]))
                                {
                                    menu.colorSetMaidPartType = stringList[1].ToMaidPartType();
                                    menu.colorSetMenuName = stringList[2].ToLower();
                                }
                            }
                            else if (stringCom == "メニューフォルダ")
                            {
                                if (stringList.Length > 1 && stringList[1].ToLower() == "man")
                                {
                                    menu.isMan = true;
                                }
                            }
                        }
                    }
                }

                FixMenu(menu, menuFileName);

                return menu;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
                return null;
            }
        }

        private static void FixMenu(MenuInfo menu, string menuFileName)
        {
            // メニュー名がない場合はファイル名を使用
            if (string.IsNullOrEmpty(menu.name))
            {
                menu.name = Path.GetFileNameWithoutExtension(menuFileName);
            }

            // パス修正
            menu.path = FixMenuPath(menu.path, menuFileName);

            // 説明の改行
            if (!string.IsNullOrEmpty(menu.setumei))
            {
                menu.setumei = menu.setumei.Replace("《改行》", "\n");
            }

            // バリデーション元メニュー名検索
            if (_variationRegex.IsMatch(menu.fileName))
            {
                var baseFileName = _variationRegex.Replace(menu.fileName, "");
                baseFileName = baseFileName.Replace("_i.", "_i_.");
                menu.variationBaseFileName = baseFileName;
            }

            // 非表示メニュー
            if (!MaidPartUtils.IsEditableType(menu.maidPartType) ||
                menu.fileName.Contains("_zurashi") ||
                menu.fileName.Contains("_mekure") ||
                menu.fileName.Contains("_porori") ||
                menu.fileName.Contains("_back"))
            {
                menu.isHidden = true;
            }
        }

        private static string FixMenuPath(string menuPath, string menuFileName)
        {
            try
            {
                if (string.IsNullOrEmpty(menuPath))
                {
                    menuPath = string.Empty;
                }
                else
                {
                    menuPath = menuPath.Replace("assets/", "")
                            .Replace("menu/", "")
                            .Replace("parts/", "")
                            .Replace("dress/", "");
                    menuPath = menuPath.Replace('/', Path.DirectorySeparatorChar);
                    menuPath = Path.Combine(Path.GetDirectoryName(menuPath), menuFileName);
                }
            }
            catch (Exception)
            {
                menuPath = string.Empty;
            }

            if (!menuPath.Contains(Path.DirectorySeparatorChar))
            {
                menuPath = Path.Combine("menu", menuFileName);
            }

            return menuPath;
        }
    }
}
