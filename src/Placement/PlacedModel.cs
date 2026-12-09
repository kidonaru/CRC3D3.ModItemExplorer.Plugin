using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>置いたモデル 1 体。値を変えるのは PlacementManager だけ</summary>
    public sealed class PlacedModel
    {
        internal PlacementState state;
        internal Maid character;
        internal Transform bone;
        internal float nextBoneLookup;

        public int Id => state.Id;
        public string MenuFile => state.MenuFile;
        public string DisplayName => state.DisplayName;
        public bool Visible => state.Visible;
        /// <summary>アタッチ中はボーン基準、それ以外はワールド</summary>
        public Vector3 Position => state.Position;
        public Quaternion Rotation => state.Rotation;
        public Vector3 Scale => state.Scale;
        /// <summary>ワールドに置いていれば null</summary>
        public AttachTarget Attach => state.IsAttached ? new AttachTarget(state.AttachCharacterGuid, state.AttachBoneName) : null;
        /// <summary>アタッチ先のボーンが今は見つからず、最後の姿勢のまま止めている</summary>
        public bool AttachTargetMissing { get; internal set; }

        /// <summary>プラグインのルートの子。Content.Root の親</summary>
        public GameObject Wrapper { get; }
        /// <summary>読み込めていなければ null で、理由は LoadError にある</summary>
        public ModelInstance Content { get; internal set; }
        public string LoadError { get; internal set; }

        internal PlacedModel(GameObject wrapper, PlacementState state)
        {
            Wrapper = wrapper;
            this.state = state;
        }

        public PlacementState CaptureState() => state.Clone();
    }
}
