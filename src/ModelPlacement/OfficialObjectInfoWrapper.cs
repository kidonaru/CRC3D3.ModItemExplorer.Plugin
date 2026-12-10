using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class OfficialObjectInfoWrapper
    {
        public string fileName { get; set; }
        /// <summary>読んだ .menu のフルパス</summary>
        public string filePath { get; set; }
        public string placementType { get; set; }

        public OfficialObjectInfoWrapper()
        {
        }
    }
}