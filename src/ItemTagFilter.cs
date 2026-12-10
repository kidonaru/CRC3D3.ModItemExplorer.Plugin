using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>表示中の一覧をタグで絞り込む。フォルダは配下のアイテムのタグも選択肢にし、絞り込み中は該当するアイテムを配下に含むものだけ残す</summary>
    public class ItemTagFilter
    {
        /// <summary>絞り込まない (「すべて」) ことを表すタグ</summary>
        public const string AllTags = "";

        private string _selectedTag = AllTags;

        /// <summary>選択中のタグ。フォルダを移動しても維持する</summary>
        public string selectedTag
        {
            get => _selectedTag;
            set => _selectedTag = value ?? AllTags;
        }

        public bool isActive => _selectedTag != AllTags;

        /// <summary>絞り込み結果。Refresh が作り直す</summary>
        public TempDirItem filteredItem { get; } = new TempDirItem
        {
            children = new List<ITileViewContent>(1024),
            notifiesTreeChange = false,
        };

        private class DescendantTags
        {
            public readonly List<string> orderedTags = new List<string>();
            public readonly HashSet<string> tagSet = new HashSet<string>();

            public bool hasUnknown;
        }

        private DirItem _builtSource = null;
        private string _builtTag = null;
        private int _builtTreeVersion = -1;
        private readonly List<ITileViewContent> _builtSourceChildren = new List<ITileViewContent>(1024);

        private readonly Dictionary<ITileViewContent, DescendantTags> _descendantTagsCache
            = new Dictionary<ITileViewContent, DescendantTags>();
        private int _cacheTreeVersion = -1;

        private readonly HashSet<string> _seenTags = new HashSet<string>();

        private readonly List<ITileViewContent> _workFiles = new List<ITileViewContent>(1024);

        /// <summary>次の Refresh で必ず作り直させる</summary>
        public void Invalidate()
        {
            _builtSource = null;
        }

        /// <summary>
        /// 絞り込み結果とタグの選択肢を作り直す。一覧が変わっていなければ何もしない。
        /// アイテムツリーを読むので、ロード中 (ワーカーが書き換えている間) は呼ばないこと
        /// </summary>
        public void Refresh(DirItem source, List<string> tagOptions)
        {
            var treeVersion = ModItemManager.treeVersion;
            if (IsUpToDate(source, treeVersion))
            {
                return;
            }

            _builtSource = source;
            _builtTag = _selectedTag;
            _builtTreeVersion = treeVersion;
            _builtSourceChildren.Clear();
            if (source?.children != null)
            {
                _builtSourceChildren.AddRange(source.children);
            }

            if (_cacheTreeVersion != treeVersion)
            {
                _descendantTagsCache.Clear();
                _cacheTreeVersion = treeVersion;
            }

            tagOptions.Clear();
            tagOptions.Add(AllTags);
            _seenTags.Clear();

            filteredItem.itemPath = source?.itemPath ?? "";
            filteredItem.RemoveAllChildren();

            if (source?.children != null)
            {
                foreach (var child in source.children)
                {
                    bool matches;
                    if (child.isDir)
                    {
                        var descendantTags = GetDescendantTags(child);
                        foreach (var tag in descendantTags.orderedTags)
                        {
                            AddTagOption(tag, tagOptions);
                        }
                        matches = descendantTags.hasUnknown || descendantTags.tagSet.Contains(_selectedTag);
                    }
                    else
                    {
                        var tag = PeekTag(child);
                        AddTagOption(tag, tagOptions);
                        matches = tag == null || tag == _selectedTag;
                    }

                    if (isActive && matches)
                    {
                        filteredItem.children.Add(child);
                    }
                }
            }

            if (!tagOptions.Contains(_selectedTag))
            {
                tagOptions.Add(_selectedTag);
            }
        }

        private bool IsUpToDate(DirItem source, int treeVersion)
        {
            if (source != _builtSource
                || _builtTag != _selectedTag
                || _builtTreeVersion != treeVersion)
            {
                return false;
            }

            var children = source?.children;
            var builtCount = _builtSourceChildren.Count;
            if ((children?.Count ?? 0) != builtCount)
            {
                return false;
            }

            for (var i = 0; i < builtCount; i++)
            {
                if (!ReferenceEquals(children[i], _builtSourceChildren[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private DescendantTags GetDescendantTags(ITileViewContent dir)
        {
            DescendantTags result;
            if (_descendantTagsCache.TryGetValue(dir, out result))
            {
                return result;
            }

            result = new DescendantTags();
            _workFiles.Clear();
            dir.GetAllFiles(_workFiles);

            foreach (var file in _workFiles)
            {
                var tag = PeekTag(file);
                if (tag == null)
                {
                    result.hasUnknown = true;
                }
                else if (tag.Length > 0 && result.tagSet.Add(tag))
                {
                    result.orderedTags.Add(tag);
                }
            }

            _workFiles.Clear();

            _descendantTagsCache[dir] = result;
            return result;
        }

        private void AddTagOption(string tag, List<string> tagOptions)
        {
            if (!string.IsNullOrEmpty(tag) && _seenTags.Add(tag))
            {
                tagOptions.Add(tag);
            }
        }

        private static string PeekTag(ITileViewContent item)
        {
            return item.tag ?? "";
        }
    }
}
