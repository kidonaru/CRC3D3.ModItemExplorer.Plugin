namespace CRC3D3.ModItemExplorer.Plugin
{
    public class BgObjectInfo
    {
        public string category;
        public string name;
        public string officialAssetName;
        public string cachePath;
        public string arcFile;
        public long resourceId;
        public bool isCom3d2 => arcFile != null || resourceId != 0 || cachePath != null;
        public string neiPath;
        public string bundlePath;
        public string assetName => bundlePath == null ? officialAssetName : System.IO.Path.GetFileName(bundlePath);
    }
}
