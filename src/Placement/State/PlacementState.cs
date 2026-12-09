using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 配置 1 体の状態。履歴とプリセットに使い、XmlSerializer で書ける。
    /// アタッチ中は Position・Rotation・Scale がボーン基準のオフセット、それ以外はワールドの値
    /// </summary>
    public sealed class PlacementState
    {
        public int Id;
        /// <summary>選んだ .menu のフルパス。そこに無ければ、同名で最も近いフォルダーのものを使う</summary>
        public string MenuPath;
        public string DisplayName;
        public bool Visible = true;
        public Vector3 Position;
        public Quaternion Rotation = Quaternion.identity;
        public Vector3 Scale = Vector3.one;
        /// <summary>アタッチしていなければ AttachBoneName とともに null</summary>
        public string AttachCharacterGuid;
        public string AttachBoneName;
        /// <summary>アタッチ先のボーンの最後のワールド姿勢。ボーンが見つからない間はこれを基準に置く</summary>
        public Vector3 BonePosition;
        public Quaternion BoneRotation = Quaternion.identity;

        public bool IsAttached => AttachCharacterGuid != null;

        public PlacementState Clone() => (PlacementState)MemberwiseClone();

        /// <summary>利用者が決める値がすべて同じか。ボーンの姿勢はボーンから毎フレーム取り直すので比べない</summary>
        public bool SameAs(PlacementState other)
        {
            return Id == other.Id
                && string.Equals(MenuPath, other.MenuPath, StringComparison.OrdinalIgnoreCase)
                && DisplayName == other.DisplayName
                && Visible == other.Visible
                && Position.Equals(other.Position)
                && Rotation.Equals(other.Rotation)
                && Scale.Equals(other.Scale)
                && AttachCharacterGuid == other.AttachCharacterGuid
                && AttachBoneName == other.AttachBoneName;
        }

        /// <summary>ファイルから読んだ値を確かめ、空のアタッチ先を null にそろえる。問題が無ければ null</summary>
        internal string Normalize()
        {
            if (Id <= 0)
                return $"Id が正の数ではありません: {Id}";
            if (string.IsNullOrEmpty(MenuPath))
                return $"Id {Id} の MenuPath がありません";
            if (string.IsNullOrEmpty(AttachCharacterGuid) || string.IsNullOrEmpty(AttachBoneName))
            {
                AttachCharacterGuid = null;
                AttachBoneName = null;
            }
            if (!IsFinite(Position) || !IsFinite(Scale) || !IsFinite(BonePosition))
                return $"Id {Id} の位置か拡縮が数ではありません";
            if (!IsRotation(Rotation) || !IsRotation(BoneRotation))
                return $"Id {Id} の回転が正しくありません";
            return null;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static bool IsRotation(Quaternion q)
        {
            if (!IsFinite(q.x) || !IsFinite(q.y) || !IsFinite(q.z) || !IsFinite(q.w))
                return false;
            var lengthSquared = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return Math.Abs(lengthSquared - 1f) < 1e-3f;
        }
    }

    /// <summary>アタッチ先。キャラは status.guid、ボーンは body0.m_trBones の子孫の名前で指す</summary>
    public sealed class AttachTarget
    {
        public string CharacterGuid { get; }
        public string BoneName { get; }

        public AttachTarget(string characterGuid, string boneName)
        {
            CharacterGuid = characterGuid ?? throw new ArgumentNullException(nameof(characterGuid));
            BoneName = boneName ?? throw new ArgumentNullException(nameof(boneName));
        }
    }
}
