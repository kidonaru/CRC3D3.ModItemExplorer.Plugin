using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public class OfficialObjectInfoWrapper
    {
        public object original { get; set; }

        public int type { get; set; }
        public string label { get; set; }
        public string fileName { get; set; }
        /// <summary>読んだ .menu のフルパス</summary>
        public string filePath { get; set; }
        public string prefabName { get; set; }
        public int myRoomId { get; set; }
        public long bgObjectId { get; set; }

        public OfficialObjectInfoWrapper()
        {
        }
    }
}