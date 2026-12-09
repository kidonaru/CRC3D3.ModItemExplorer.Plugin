using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class StudioModelStatWrapper
    {
        public object original { get; set; }

        public object info { get; set; }
        public int group { get; set; }
        public string name { get; set; }
        public string displayName { get; set; }
        public int attachPoint { get; set; }
        public int attachMaidSlotNo { get; set; }
        public object obj { get; set; }
        public string pluginName { get; set; }
        public bool visible { get; set; }

        public OfficialObjectInfoWrapper infoWrapper { get; set; }

        public StudioModelStatWrapper()
        {
        }
    }
}