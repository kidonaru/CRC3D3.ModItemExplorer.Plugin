namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>プラグインが作る UnityEngine.Object の名前の接頭辞。RuntimeChecks.Census はこれで数える</summary>
    internal static class ObjectNames
    {
        /// <summary>配置したモデルの GameObject・Mesh・Material・Texture2D</summary>
        public const string Model = "MIE:";
        /// <summary>アイテムの一覧のアイコン。Model で始めない</summary>
        public const string Icon = "MIE-icon:";
    }
}
