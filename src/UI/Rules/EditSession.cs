namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>数値の欄を変えた操作の種類</summary>
    public enum EditGesture
    {
        /// <summary>リセットのボタンなど、1 回で終わる操作</summary>
        Click,
        /// <summary>ラベルを押したまま左右に動かす</summary>
        Drag,
        /// <summary>入力欄にキーで打つ</summary>
        Typing,
    }

    /// <summary>
    /// 数値の欄の 1 回の入力を、履歴の 1 件にまとめる範囲を決める。
    /// ドラッグはマウスを離すまで、打ち込みは同じ欄にキーボードのフォーカスがあってクリックの無い間を 1 件にする
    /// </summary>
    public sealed class EditSession
    {
        private EditGesture _gesture;
        private int _control;

        public bool IsOpen { get; private set; }
        /// <summary>開いている入力の配置</summary>
        public int PlacementId { get; private set; }

        /// <summary>値を変える前に呼ぶ。開いている入力の続きなら true (今の履歴に足す)</summary>
        public bool Continues(int placementId, EditGesture gesture, int keyboardControl)
        {
            return IsOpen && gesture != EditGesture.Click && placementId == PlacementId && gesture == _gesture
                && (gesture != EditGesture.Typing || keyboardControl == _control);
        }

        /// <summary>新しい入力を開く。Click は開かずに false を返す (呼び出し側はその変更だけで 1 件にする)</summary>
        public bool Open(int placementId, EditGesture gesture, int keyboardControl)
        {
            if (gesture == EditGesture.Click)
                return false;
            IsOpen = true;
            PlacementId = placementId;
            _gesture = gesture;
            _control = keyboardControl;
            return true;
        }

        /// <summary>毎フレーム呼ぶ。開いている入力を確定すべきなら true</summary>
        /// <param name="mouseHeld">左ボタンを押している</param>
        /// <param name="mousePressed">このフレームでどれかのボタンを押した</param>
        public bool ShouldCommit(bool mouseHeld, bool mousePressed, int keyboardControl, int selectedId)
        {
            if (!IsOpen)
                return false;
            if (selectedId != PlacementId)
                return true;
            return _gesture == EditGesture.Drag
                ? !mouseHeld
                : mousePressed || keyboardControl != _control;
        }

        public void Close()
        {
            IsOpen = false;
            PlacementId = 0;
        }
    }
}
