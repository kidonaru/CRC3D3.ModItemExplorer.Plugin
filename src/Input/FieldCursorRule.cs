namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// フィールドの移動中にゲームがロックして隠すカーソルを、ウィンドウの表示中だけ出すための判断
    /// </summary>
    public static class FieldCursorRule
    {
        public enum Action
        {
            None,
            Unlock,
            Relock,
        }

        /// <summary>
        /// このフレームでカーソルのロックをどうするかを返す。
        /// isUnlockedByPlugin は、今の表示の間にこのプラグインがロックを外したかどうか
        /// </summary>
        public static Action Decide(bool isWindowShown, bool isCursorLocked, bool isFieldMoveMode, bool isUnlockedByPlugin)
        {
            if (isWindowShown)
                return isCursorLocked && isFieldMoveMode ? Action.Unlock : Action.None;

            if (!isUnlockedByPlugin)
                return Action.None;

            return !isCursorLocked && isFieldMoveMode ? Action.Relock : Action.None;
        }
    }
}
