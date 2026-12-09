namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>一覧の 1 行。配置できる (additem を持つ) .menu だけがなる</summary>
    public sealed class MenuItem
    {
        public string Path;
        public string FileName;
        public string Name;
        public string Category;
        public string Description;
        /// <summary>無ければ null</summary>
        public string IconFile;
        /// <summary>最初の additem のモデル</summary>
        public string ModelFile;
        /// <summary>ルートからの相対フォルダー。ルートの直下なら空文字</summary>
        public string Folder;
        public int RootIndex;
    }
}
