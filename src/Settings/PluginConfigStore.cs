using System;
using System.IO;
using System.Xml.Serialization;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 設定ファイルの読み書き。コンストラクタで読み、ファイルが無いか壊れていれば既定値で書き出す。
    /// 壊れたファイルを .bak へ退避できなければ、そのファイルを残すため保存しない
    /// </summary>
    public sealed class PluginConfigStore
    {
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(PluginConfig));

        private readonly string _path;
        private readonly Action<string> _warn;
        private bool _keepBrokenFile;

        public PluginConfig Config { get; }

        public PluginConfigStore(string path, Action<string> warn)
        {
            _path = path;
            _warn = warn;
            var loaded = Load();
            Config = loaded ?? new PluginConfig();
            if (loaded == null)
            {
                Save();
            }
        }

        /// <summary>失敗しても例外を出さず警告する</summary>
        public void Save()
        {
            if (_keepBrokenFile)
            {
                _warn("壊れた設定ファイルを退避できなかったため、設定を保存しません: " + _path);
                return;
            }
            try
            {
                AtomicFile.Write(_path, stream => Serializer.Serialize(stream, Config));
            }
            catch (Exception e)
            {
                _warn("設定ファイルの保存に失敗しました: " + _path + " " + e.Message);
            }
        }

        private PluginConfig Load()
        {
            if (!File.Exists(_path))
            {
                return null;
            }
            try
            {
                using (var stream = File.OpenRead(_path))
                {
                    return (PluginConfig)Serializer.Deserialize(stream);
                }
            }
            catch (Exception e)
            {
                _keepBrokenFile = !BrokenFileBackup.MoveAside(_path, e, _warn);
                return null;
            }
        }
    }
}
