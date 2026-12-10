using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>yaw と pitch は Unity の eulerAngles と同じ度数。pitch は正で下を向く</summary>
    public struct FreeCameraOrbit
    {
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

        public const float MaxDistance = 100f;
        public const float FastMultiplier = 4f;
        public const float MaxPitch = 89f;

        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;

        /// <summary>position から forward を向くカメラの distance 先を注視点にする。distance は MinDistance〜MaxDistance、pitch は ±MaxPitch に収める</summary>
        public static FreeCameraOrbit Enter(Vector3 position, Vector3 forward, float distance)
        {
            var horizontal = Math.Sqrt((double)forward.x * forward.x + (double)forward.z * forward.z);
            var yaw = (float)(Math.Atan2(forward.x, forward.z) * Rad2Deg);
            var pitch = Clamp((float)(Math.Atan2(-forward.y, horizontal) * Rad2Deg), -MaxPitch, MaxPitch);
            distance = Clamp(distance, MinDistance, MaxDistance);
            var target = position + Forward(yaw, pitch) * distance;
            return new FreeCameraOrbit
            {
                target = target,
                targetGoal = target,
                distance = distance,
                targetDistance = distance,
                yaw = yaw,
                pitch = pitch,
            };
        }

        public static FreeCameraOrbit Step(FreeCameraOrbit orbit, FreeCameraInput input)
        {
            var forward = Forward(orbit.yaw, orbit.pitch);
            var right = Right(orbit.yaw);
            var up = Up(orbit.yaw, orbit.pitch);

            orbit.xVelocity += input.rotate.x * RotateSpeedX;
            orbit.yVelocity -= input.rotate.y * RotateSpeedY;
            orbit.targetDistance = Clamp(orbit.targetDistance - input.zoom * ZoomSpeed, MinDistance, MaxDistance);
            orbit.targetGoal += (right * -input.pan.x + up * -input.pan.y) * MoveSpeed;
            var moveSpeed = input.fast ? MoveSpeed * FastMultiplier : MoveSpeed;
            orbit.targetGoal += (right * input.move.x + Vector3.up * input.move.y + forward * input.move.z) * moveSpeed;

            orbit.yaw += orbit.xVelocity;
            orbit.pitch = Clamp(orbit.pitch + orbit.yVelocity, -MaxPitch, MaxPitch);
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
