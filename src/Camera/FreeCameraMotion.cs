using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>yaw と pitch は Unity の eulerAngles と同じ度数。pitch は正で下を向く</summary>
    public struct FreeCameraOrbit
    {
        public FreeCameraOrbit(Vector3 target, float distance, float yaw, float pitch) : this()
        {
            this.target = targetGoal = target;
            this.distance = targetDistance = distance;
            this.yaw = yaw;
            this.pitch = pitch;
        }

        public Vector3 target;
        /// <summary>入力で動く注視点。target はここへ毎フレーム寄っていく</summary>
        public Vector3 targetGoal;
        public float distance;
        /// <summary>入力で動く距離。distance はここへ毎フレーム寄っていく</summary>
        public float targetDistance;
        public float yaw;
        public float pitch;
        /// <summary>yaw の回転の速さ (度/フレーム)</summary>
        public float xVelocity;
        /// <summary>pitch の回転の速さ (度/フレーム)</summary>
        public float yVelocity;
    }

    public struct FreeCameraInput
    {
        /// <summary>Input.GetAxis("Mouse X/Y")</summary>
        public Vector2 rotate;
        /// <summary>Input.GetAxis("Mouse ScrollWheel")</summary>
        public float zoom;
        /// <summary>x が右、y が真上、z が前。各成分は -1 から 1</summary>
        public Vector3 move;
        public bool fast;
    }

    /// <summary>注視点の周りを回るカメラ。Unity のネイティブ呼び出しを使わず、フレーム単位で進める</summary>
    public static class FreeCameraMotion
    {
        // COM3D2 の実機の UltimateOrbitCamera から読んだ値
        public const float RotateSpeedX = 1f;
        public const float RotateSpeedY = 1f;
        public const float MoveSpeed = 0.03f;
        public const float DampeningX = 0.833f;
        public const float DampeningY = 0.839f;
        public const float SmoothingZoom = 0.3f;
        public const float SmoothingMove = 0.3f;
        public const float MinDistance = 0.1f;

        public const float FastMultiplier = 4f;
        public const float MaxPitch = 90f;
        private const float BaseMoveDistance = 3f;
        // 注視点より奥の地形も描画できるように余白を残す。
        private const float FarClipFraction = 0.95f;

        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;

        /// <summary>カメラの正面に注視点を置く。指定距離が MinDistance 未満なら MinDistance を使う。</summary>
        public static FreeCameraOrbit Enter(Vector3 position, Vector3 forward, float distance)
        {
            var horizontal = Math.Sqrt((double)forward.x * forward.x + (double)forward.z * forward.z);
            var yaw = (float)(Math.Atan2(forward.x, forward.z) * Rad2Deg);
            var pitch = Clamp((float)(Math.Atan2(-forward.y, horizontal) * Rad2Deg), -MaxPitch, MaxPitch);
            distance = Math.Max(distance, MinDistance);
            var target = position + Forward(yaw, pitch) * distance;
            return new FreeCameraOrbit(target, distance, yaw, pitch);
        }

        public static FreeCameraOrbit Focus(FreeCameraOrbit orbit, Bounds bounds, float fieldOfView, float aspect,
            float farClipPlane)
        {
            // 縦横の狭い方の画角に、モデル全体を包む球を余白付きで収める。
            var halfAngle = Math.Atan(Math.Tan(fieldOfView * Deg2Rad / 2) * Math.Min(1f, aspect));
            var distance = (float)(bounds.extents.magnitude * 1.1 / Math.Sin(halfAngle));
            distance = Clamp(distance, MinDistance, farClipPlane * FarClipFraction);
            return new FreeCameraOrbit(bounds.center, distance, orbit.yaw, orbit.pitch);
        }

        public static FreeCameraOrbit Step(FreeCameraOrbit orbit, FreeCameraInput input, float farClipPlane)
        {
            var moveSpeed = MoveSpeed * Math.Max(1f, orbit.distance / BaseMoveDistance);
            if (input.fast)
            {
                moveSpeed *= FastMultiplier;
            }
            var move = Right(orbit.yaw) * input.move.x + Vector3.up * input.move.y + Forward(orbit.yaw, 0f) * input.move.z;
            orbit.targetGoal += move * moveSpeed;
            orbit.targetDistance = Clamp(orbit.targetDistance * (float)Math.Exp(-input.zoom), MinDistance, farClipPlane * FarClipFraction);

            orbit.xVelocity += input.rotate.x * RotateSpeedX;
            orbit.yVelocity -= input.rotate.y * RotateSpeedY;
            orbit.yaw += orbit.xVelocity;
            var pitch = orbit.pitch + orbit.yVelocity;
            orbit.pitch = Clamp(pitch, -MaxPitch, MaxPitch);
            if (orbit.pitch != pitch)
            {
                orbit.yVelocity = 0f;
            }
            orbit.xVelocity *= DampeningX;
            orbit.yVelocity *= DampeningY;

            orbit.distance += (orbit.targetDistance - orbit.distance) * SmoothingZoom;
            orbit.target += (orbit.targetGoal - orbit.target) * SmoothingMove;
            return orbit;
        }

        public static Vector3 Position(FreeCameraOrbit orbit)
        {
            return orbit.target - Forward(orbit.yaw, orbit.pitch) * orbit.distance;
        }

        public static Vector3 Forward(float yaw, float pitch)
        {
            var y = yaw * Deg2Rad;
            var p = pitch * Deg2Rad;
            var horizontal = Math.Cos(p);
            return new Vector3((float)(Math.Sin(y) * horizontal), (float)-Math.Sin(p), (float)(Math.Cos(y) * horizontal));
        }

        private static Vector3 Right(float yaw)
        {
            var y = yaw * Deg2Rad;
            return new Vector3((float)Math.Cos(y), 0f, (float)-Math.Sin(y));
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
