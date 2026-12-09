using System;
using System.IO;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class AtomicFile
    {
        /// <summary>
        /// path + ".tmp" に書いてから path と置き換える。フォルダーが無ければ作る。
        /// 失敗したら .tmp を消して例外を投げ直し、前のファイルは残す
        /// </summary>
        public static void Write(string path, Action<Stream> write)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            try
            {
                using (var stream = File.Create(tmp))
                    write(stream);
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
            }
            catch
            {
                try
                {
                    File.Delete(tmp);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                }
                throw;
            }
        }
    }
}
