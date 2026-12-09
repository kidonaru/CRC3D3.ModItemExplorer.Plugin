using System;
using System.IO;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>読めない設定ファイルを path + ".bak" へ移す。次の保存で上書きして中身を失わないため</summary>
    internal static class BrokenFileBackup
    {
        /// <summary>移せなければ false (元のファイルは残っている)</summary>
        public static bool MoveAside(string path, Exception error, Action<string> warn)
        {
            var backup = path + ".bak";
            try
            {
                if (File.Exists(backup))
                {
                    File.Delete(backup);
                }
                File.Move(path, backup);
                warn("設定ファイルを読めないため " + backup + " へ退避しました: " + error.Message);
                return true;
            }
            catch (Exception moveError)
            {
                warn("設定ファイルを読めず、" + backup + " への退避にも失敗しました: " + error.Message + " / " + moveError.Message);
                return false;
            }
        }
    }
}
