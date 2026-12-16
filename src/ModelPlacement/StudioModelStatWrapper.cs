using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class StudioModelStatWrapper
    {
        public int group { get; set; }
        public string name { get; set; }
        public string displayName { get; set; }
        public object obj { get; set; }
        public string pluginName { get; set; }
        public bool visible { get; set; }
        public bool isDirectory => infoWrapper?.placementType == ModelPlacementType.Directory;

        internal List<(Collider collider, Renderer sky)> colliders;
        public bool hasSky { get; internal set; }

        private bool _skyVisible;
        public bool skyVisible
        {
            get => _skyVisible;
            set
            {
                if (!hasSky || _skyVisible == value) return;
                _skyVisible = value;
                foreach (var part in colliders)
                {
                    if (part.sky == null) continue;
                    part.sky.enabled = value;
                    part.collider.enabled = value && collisionEnabled;
                }
            }
        }

        private bool _collisionEnabled = true;
        public bool collisionEnabled
        {
            get => _collisionEnabled;
            set
            {
                if (_collisionEnabled == value) return;
                _collisionEnabled = value;
                foreach (var part in colliders)
                    part.collider.enabled = value && (part.sky == null || skyVisible);
            }
        }

        public OfficialObjectInfoWrapper infoWrapper { get; set; }

        public StudioModelStatWrapper()
        {
        }
    }
}
