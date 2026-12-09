using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public sealed class MenuAddItem
    {
        public string ModelFile { get; internal set; }
        /// <summary>引数が無ければ null</summary>
        public string SlotName { get; internal set; }
    }

    public sealed class MenuMaterialChange
    {
        public string SlotName { get; internal set; }
        public int MaterialIndex { get; internal set; }
        public string MateFile { get; internal set; }
    }

    public sealed class MenuTextureChange
    {
        public string SlotName { get; internal set; }
        public int MaterialIndex { get; internal set; }
        public string PropertyName { get; internal set; }
        public string TexFile { get; internal set; }
    }

    public sealed class MenuData
    {
        public int Version { get; internal set; }
        public string Name { get; internal set; }
        public string Category { get; internal set; }
        public string Description { get; internal set; }
        /// <summary>icon か icons が無ければ null</summary>
        public string IconFile { get; internal set; }
        public List<MenuAddItem> AddItems { get; } = new List<MenuAddItem>();
        public List<MenuMaterialChange> MaterialChanges { get; } = new List<MenuMaterialChange>();
        public List<MenuTextureChange> TextureChanges { get; } = new List<MenuTextureChange>();

        /// <summary>スロット名が null なら全部。ゲームと同じく大文字小文字を区別しない</summary>
        public IEnumerable<MenuMaterialChange> MaterialChangesFor(string slotName)
        {
            return MaterialChanges.Where(c => IsSameSlot(slotName, c.SlotName));
        }

        /// <summary>スロット名が null なら全部。ゲームと同じく大文字小文字を区別しない</summary>
        public IEnumerable<MenuTextureChange> TextureChangesFor(string slotName)
        {
            return TextureChanges.Where(c => IsSameSlot(slotName, c.SlotName));
        }

        private static bool IsSameSlot(string target, string slotName)
        {
            return target == null || string.Equals(target, slotName, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Menu.ProcScriptBin と同じ順で、配置と一覧に要るコマンドだけを読む。
    /// CRC には #if isplugin で調べるプラグインが無いので、条件は常に偽として #else 側を読む。
    /// </summary>
    public static class MenuParser
    {
        public static ParseResult<MenuData> Parse(byte[] data) => BinReader.Run(data, Read, TailClassifier.ZeroByte);

        private static MenuData Read(BinReader r)
        {
            r.ExpectHeader("CM3D2_MENU");
            var menu = new MenuData { Version = r.ReadInt32() };
            r.ReadString();
            menu.Name = r.ReadString();
            menu.Category = r.ReadString();
            menu.Description = r.ReadString();
            r.ReadInt32();

            var skipping = false;
            var conditionWasTrue = false;
            var line = new StringBuilder();
            while (true)
            {
                int argCount = r.ReadByte();
                if (argCount == 0)
                    break;
                line.Clear();
                for (var i = 0; i < argCount; i++)
                    line.Append('"').Append(r.ReadString()).Append("\" ");
                var text = line.ToString();
                var command = GetStringCom(text);
                var args = GetStringList(text);
                switch (command)
                {
                    case "#if":
                        if (IsPluginCondition(args))
                        {
                            skipping = true;
                            conditionWasTrue = false;
                        }
                        break;
                    case "#else":
                        skipping = conditionWasTrue;
                        conditionWasTrue = false;
                        break;
                    case "#endif":
                        skipping = false;
                        conditionWasTrue = false;
                        break;
                }
                // ゲームと同じく、終わりは引数の数 0 だけで決まり、end コマンドでは止めない
                if (!skipping)
                    ProcCommand(menu, command, args);
            }
            return menu;
        }

        /// <summary>ゲームの判定と同じ添字で引数を見る。ゲームが例外で止まる短い #if は失敗にする</summary>
        private static bool IsPluginCondition(string[] args)
        {
            RequireArgs(args, 2);
            if (!string.Equals(args[1], "isplugin", StringComparison.OrdinalIgnoreCase))
                return false;
            RequireArgs(args, 3);
            if (args[2] != "in")
                return false;
            RequireArgs(args, 4);
            return true;
        }

        private static void RequireArgs(string[] args, int count)
        {
            if (args.Length < count)
                throw new ParseException($"#if の引数が足りません: {string.Join(" ", args)}");
        }

        private static void ProcCommand(MenuData menu, string command, string[] args)
        {
            switch (command)
            {
                case "name":
                    if (args.Length > 1 && args[1].Length > 0)
                        menu.Name = args[1];
                    break;
                case "setumei":
                    if (args.Length > 1 && args[1].Length > 0)
                        menu.Description = args[1];
                    break;
                case "category":
                    if (args.Length > 1 && args[1].Length > 0)
                        menu.Category = args[1];
                    break;
                case "icon":
                case "icons":
                    if (args.Length > 1 && args[1].Length > 0)
                        menu.IconFile = args[1];
                    break;
                case "additem":
                    if (args.Length >= 2)
                        menu.AddItems.Add(new MenuAddItem { ModelFile = args[1], SlotName = args.Length >= 3 ? args[2] : null });
                    break;
                case "マテリアル変更":
                    // 番号が mpn= 形式のものは装着スロットが無いと決まらないので捨てる
                    if (args.Length >= 4 && int.TryParse(args[2], out var mateIndex))
                        menu.MaterialChanges.Add(new MenuMaterialChange { SlotName = args[1], MaterialIndex = mateIndex, MateFile = args[3] });
                    break;
                case "tex":
                case "テクスチャ変更":
                    // tex には引数の少ないリセット用の形があり、それは配置に関係しない
                    if (args.Length >= 5 && int.TryParse(args[2], out var texIndex))
                        menu.TextureChanges.Add(new MenuTextureChange { SlotName = args[1], MaterialIndex = texIndex, PropertyName = args[3], TexFile = args[4] });
                    break;
            }
        }

        /// <summary>UTY.GetStringCom と同じ。先頭が / ならコメントとして空を返す</summary>
        internal static string GetStringCom(string s)
        {
            var i = 0;
            while (i < s.Length && IsSpace(s[i]))
                i++;
            if (i < s.Length && s[i] == '/')
                return "";
            var sb = new StringBuilder();
            if (i < s.Length && s[i] == '"')
            {
                for (i++; i < s.Length && s[i] != '"'; i++)
                    sb.Append(s[i]);
            }
            else
            {
                for (; i < s.Length && !IsSpace(s[i]); i++)
                    sb.Append(s[i]);
            }
            return sb.ToString().ToLowerInvariant();
        }

        /// <summary>UTY.GetStringList と同じ分割</summary>
        internal static string[] GetStringList(string s)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            var i = 0;
            while (i < s.Length)
            {
                while (i < s.Length && (IsSpace(s[i]) || s[i] == '\r'))
                    i++;
                if (i == s.Length)
                    break;
                if (s[i] == '"')
                {
                    for (i++; i < s.Length && s[i] != '"'; i++)
                        sb.Append(s[i]);
                    i++;
                }
                else
                {
                    for (; i < s.Length && !IsSpace(s[i]) && s[i] != '\r'; i++)
                        sb.Append(s[i]);
                }
                list.Add(sb.ToString());
                sb.Clear();
            }
            return list.ToArray();
        }

        private static bool IsSpace(char c) => c == ' ' || c == '\t' || c == '　';
    }
}
