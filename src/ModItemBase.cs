using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public enum ModItemType
    {
        Dir,
        Mod,
        Model,
        BgObject,
        Template,
    }

    public abstract class ModItemBase : TileViewContentBase
    {
        public virtual ModItemType itemType { get; set; }

        public override bool isDir
        {
            get => itemType == ModItemType.Dir;
        }

        public override bool canFavorite { get; set; } = true;

        public override bool isFavorite
        {
            get => config.IsFavoriteItemPath(itemPath);
            set
            {
                config.SetFavoriteItemPath(itemPath, value);
                MTEUtils.EnqueueAction(() => modItemManager.UpdateFavoriteItems());
            }
        }

        public string itemName { get; set; }
        public string itemPath { get; set; }
        public virtual string fullPath { get; set; }
        public virtual MaidPartType maidPartType { get; set; }
        public virtual float priority { get; set; }
        public virtual long lastWriteAt { get; set; }

        protected static ModItemManager modItemManager => ModItemManager.instance;
        protected static ModelPlacerManager modelPlacerManager => ModelPlacerManager.instance;
        protected static TextureManager textureManager => TextureManager.instance;
        protected static Config config => ConfigManager.instance.config;

        public virtual bool IsMatch(Regex pattern)
        {
            if (!string.IsNullOrEmpty(this.name) && pattern.IsMatch(this.name))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(this.itemName) && pattern.IsMatch(this.itemName))
            {
                return true;
            }

            return false;
        }
    }

    public class ModelTemplateItem : ModItemBase
    {
        public ModelTemplate template;
        internal string thumbnailKey => "template:" + itemPath + ":" + lastWriteAt;

        public override Texture2D thum => textureManager.modelThumbnails.GetPrefab(thumbnailKey);
    }

    public class MenuItem : ModItemBase
    {
        public override string name
        {
            get => menu?.name ?? string.Empty;
        }

        public override string setumei
        {
            get => menu?.setumei ?? string.Empty;
        }

        public override string tag
        {
            get => menu != null ? menu.maidPartType.ToJpName() : string.Empty;
        }

        public override Color tagColor
        {
            get => menu != null ? MaidPartUtils.GetMaidPartColor(menu.maidPartType, config.tagBGAlpha) : Color.gray;
        }

        public override Texture2D thum
        {
            get
            {
                if (_thum != null)
                {
                    return _thum;
                }

                if (!string.IsNullOrEmpty(menu?.iconName))
                {
                    _thum = textureManager.GetTexture(menu.iconName, menu.iconData);
                    return _thum;
                }

                return textureManager.modelThumbnails.Get(menu?.fileName);
            }
            set => _thum = value;
        }

        public override MaidPartType maidPartType => menu?.maidPartType ?? MaidPartType.null_mpn;
        public override float priority => menu?.priority ?? 0f;
        public override long lastWriteAt => menu?.lastWriteAt ?? 0;

        public virtual List<MenuInfo> menuList { get; set; }
        public virtual int variationNumber { get; set; }
        public virtual Vector2 scrollPosition { get; set; }

        public MenuInfo menu
        {
            get
            {
                if (menuList != null && menuList.Count > 0)
                {
                    return menuList[0];
                }

                return null;
            }
            set
            {
                if (menuList == null)
                {
                    menuList = new List<MenuInfo>();
                }

                if (menuList.Count > 0)
                {
                    menuList[0] = value;
                }
                else
                {
                    menuList.Add(value);
                }

                nameHeight = -1f;
            }
        }

        public MenuInfo variationMenu
        {
            get => menuList?.GetOrDefault(variationNumber);
            set
            {
                if (menuList != null && menuList.Count > 0)
                {
                    variationNumber = menuList.IndexOf(value);
                    variationNumber = Mathf.Clamp(variationNumber, 0, menuList.Count - 1);
                }
            }
        }

        public void AddMenu(MenuInfo menu)
        {
            if (menuList == null)
            {
                menuList = new List<MenuInfo>();
            }

            if (!menuList.Contains(menu))
            {
                menuList.Add(menu);
            }
        }

        public override bool IsMatch(Regex pattern)
        {
            foreach (var menu in menuList)
            {
                if (menu == null)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(menu.name) && pattern.IsMatch(menu.name))
                {
                    return true;
                }
                if (!string.IsNullOrEmpty(menu.fileName) && pattern.IsMatch(menu.fileName))
                {
                    return true;
                }
                if (config.setumeiSerch && !string.IsNullOrEmpty(menu.setumei) && pattern.IsMatch(menu.setumei))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public interface IModelItem
    {
        StudioModelStatWrapper model { get; set; }
    }

    public class ModelMenuItem : MenuItem, IModelItem
    {
        public StudioModelStatWrapper model { get; set; }

        public override bool isSelected => modelPlacerManager.IsSelected(model);

        public override string name { get; set; }

        public override bool canDelete => true;
        public override bool canFavorite => false;
    }

    public class ModelBgObjectItem : BgObjectItem, IModelItem
    {
        public StudioModelStatWrapper model { get; set; }

        public override bool isSelected => modelPlacerManager.IsSelected(model);

        public override bool canDelete => true;
        public override bool canFavorite => false;
    }

    public class DirItem : ModItemBase
    {
        public override void AddChild(ITileViewContent child)
        {
            base.AddChild(child);
            ModItemManager.NotifyTreeChanged();
        }

        public override void RemoveChild(ITileViewContent child)
        {
            base.RemoveChild(child);
            ModItemManager.NotifyTreeChanged();
        }

        public override void RemoveAllChildren()
        {
            base.RemoveAllChildren();
            ModItemManager.NotifyTreeChanged();
        }

        public override Texture2D thum
        {
            get
            {
                if (children != null && children.Count > 0)
                {
                    return children[0].thum;
                }
                return null;
            }
            set => _thum = value;
        }

        public override MaidPartType maidPartType { get; set; }
        public bool isExpanded { get; set; }
        public Vector2 scrollPosition { get; set; }
        public Vector2 scrollContentSize { get; set; }

        public bool canFlatView
        {
            get => this != modItemManager.searchRootItem &&
                    this != modItemManager.rootItem &&
                    this != modItemManager.favoriteRootItem &&
                    GetDirCount(false) > 0;
        }

        private bool? _isFlatView = null;
        public bool isFlatView
        {
            get
            {
                if (_isFlatView == null)
                {
                    _isFlatView = canFlatView && GetFileCount(true) <= config.flatViewItemCount;
                }
                return _isFlatView.Value;
            }
            set
            {
                _isFlatView = value;
            }
        }

        public void ResetFlatView()
        {
            _isFlatView = null;
        }
    }

    public class TempDirItem : DirItem
    {
        public bool notifiesTreeChange { get; set; } = true;

        public override void AddChild(ITileViewContent child)
        {
            if (children == null)
            {
                children = new List<ITileViewContent>(16);
            }

            children.Add(child);
            NotifyTreeChangedIfNeeded();
        }

        public override void RemoveChild(ITileViewContent child)
        {
            if (children != null)
            {
                children.Remove(child);
            }
            NotifyTreeChangedIfNeeded();
        }

        public override void RemoveAllChildren()
        {
            if (children != null)
            {
                children.Clear();
            }
            NotifyTreeChangedIfNeeded();
        }

        private void NotifyTreeChangedIfNeeded()
        {
            if (notifiesTreeChange)
            {
                ModItemManager.NotifyTreeChanged();
            }
        }
    }
}
