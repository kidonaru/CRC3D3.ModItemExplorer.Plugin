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
        /// <summary>Input.GetAxis("Mouse X/Y")</summary>
        public Vector2 pan;
        /// <summary>Input.GetAxis("Mouse ScrollWheel")</summary>
        public float zoom;
        /// <summary>x が右、y が真上、z が前。各成分は -1 から 1</summary>
        public Vector3 move;
        public bool fast;
    }

    /// <summary>
    /// COM3D2 の UltimateOrbitCamera と同じ操作感で注視点の周りを回るカメラ。フレームごとに進め、経過時間は使わない。
    /// UnityEngine のネイティブ呼び出しを使わず、テストから動かせるように保つ
    /// </summary>
    public static class FreeCameraMotion
    {
        // COM3D2 の実機の UltimateOrbitCamera から読んだ値
        public const float RotateSpeedX = 1f;
        public const float RotateSpeedY = 1f;
        public const float ZoomSpeed = 1f;
        public const float MoveSpeed = 0.03f;
        public const float DampeningX = 0.833f;
        public const float DampeningY = 0.839f;
        public const float SmoothingZoom = 0.3f;
        public const float SmoothingMove = 0.3f;
        public const float MinDistance = 0.1f;

        private const float NormalZoomScaleDistance = 10f;
        public const float FastMultiplier = 4f;
        public const float MaxPitch = 89f;
        private const float OverheadDistance = 30f;
        private const float MinOverheadDistance = 1f;
        private const float BaseMoveHeight = 3f;
        private const float MinOverheadPitch = 45f;
        // 注視点より奥の地形も描画できるように余白を残す。
        private const float FarClipFraction = 0.95f;

        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;

        /// <summary>position から forward を向くカメラの distance 先を注視点にする</summary>
        public static FreeCameraOrbit Enter(Vector3 position, Vector3 forward, float distance)
        {
            var horizontal = Math.Sqrt((double)forward.x * forward.x + (double)forward.z * forward.z);
            var yaw = (float)(Math.Atan2(forward.x, forward.z) * Rad2Deg);
            var pitch = Clamp((float)(Math.Atan2(-forward.y, horizontal) * Rad2Deg), -MaxPitch, MaxPitch);
            distance = Math.Max(distance, MinDistance);
            var target = position + Forward(yaw, pitch) * distance;
            return new FreeCameraOrbit(target, distance, yaw, pitch);
        }

        public static FreeCameraOrbit EnterOverhead(FreeCameraOrbit orbit, float groundY)
        {
            var center = orbit.target;
            center.y = groundY;
            var distance = Math.Max(Position(orbit).y - groundY, OverheadDistance);
            return new FreeCameraOrbit(center, distance, orbit.yaw, 90f);
        }

        public static FreeCameraOrbit Focus(FreeCameraOrbit orbit, Bounds bounds, float fieldOfView, float aspect,
            float farClipPlane, bool overhead)
        {
            // 縦横の狭い方の画角に、モデル全体を包む球を余白付きで収める。
            var halfAngle = Math.Atan(Math.Tan(fieldOfView * Deg2Rad / 2) * Math.Min(1f, aspect));
            var distance = (float)(bounds.extents.magnitude * 1.1 / Math.Sin(halfAngle));
            var target = bounds.center;
            if (overhead)
            {
                // 視線を地面まで延ばし、中ドラッグの基準面を保つ。
                var forward = Forward(orbit.yaw, orbit.pitch);
                var offset = (orbit.target.y - target.y) / forward.y;
                target += forward * offset;
                distance += offset;
            }
            distance = Clamp(distance, overhead ? MinOverheadDistance : MinDistance, farClipPlane * FarClipFraction);
            return new FreeCameraOrbit(target, distance, orbit.yaw, orbit.pitch);
        }

        public static FreeCameraOrbit Step(FreeCameraOrbit orbit, FreeCameraInput input, float farClipPlane, bool overhead = false)
        {
            var maxDistance = farClipPlane * FarClipFraction;
            var forward = Forward(orbit.yaw, orbit.pitch);
            var right = Right(orbit.yaw);
            orbit.xVelocity += input.rotate.x * RotateSpeedX;
            orbit.yVelocity -= input.rotate.y * RotateSpeedY;
            var moveSpeed = input.fast ? MoveSpeed * FastMultiplier : MoveSpeed;
            if (overhead)
            {
                var height = -forward.y * orbit.distance;
                moveSpeed *= Math.Max(1f, height / BaseMoveHeight);
                var groundForward = Forward(orbit.yaw, 0f);
                orbit.targetGoal += (right * input.move.x + groundForward * input.move.z) * moveSpeed;

                // 昇降ではカメラの水平位置を、ズームでは地上の注視点を保つ。
                var distance = Clamp(orbit.targetDistance + input.move.y * moveSpeed / -forward.y, MinOverheadDistance, maxDistance);
                orbit.targetGoal += new Vector3(forward.x, 0f, forward.z) * (distance - orbit.targetDistance);
                orbit.targetDistance = Clamp(distance * (float)Math.Exp(-input.zoom), MinOverheadDistance, maxDistance);
            }
            else
            {
                var zoomSpeed = ZoomSpeed * Math.Max(1f, orbit.targetDistance / NormalZoomScaleDistance);
                orbit.targetDistance = Clamp(orbit.targetDistance - input.zoom * zoomSpeed, MinDistance, maxDistance);
                orbit.targetGoal += (right * -input.pan.x + Up(orbit.yaw, orbit.pitch) * -input.pan.y) * MoveSpeed;
                orbit.targetGoal += (right * input.move.x + Vector3.up * input.move.y + forward * input.move.z) * moveSpeed;
            }

            orbit.yaw += orbit.xVelocity;
            var pitch = orbit.pitch + orbit.yVelocity;
            orbit.pitch = overhead ? Clamp(pitch, MinOverheadPitch, 90f) : Clamp(pitch, -MaxPitch, MaxPitch);
            if (overhead && orbit.pitch != pitch)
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

        private static Vector3 Up(float yaw, float pitch)
        {
            var y = yaw * Deg2Rad;
            var p = pitch * Deg2Rad;
            var vertical = Math.Sin(p);
            return new Vector3((float)(Math.Sin(y) * vertical), (float)Math.Cos(p), (float)(Math.Cos(y) * vertical));
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
