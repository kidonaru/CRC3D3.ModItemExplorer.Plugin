using System;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>yaw と pitch は Unity の eulerAngles と同じ度数。pitch は正で下を向く</summary>
    public struct FreeCameraPose
    {
        public Vector3 position;
        public float yaw;
        public float pitch;
    }

    public struct FreeCameraInput
    {
        /// <summary>x が右、y が上、z が前。各成分は -1 から 1</summary>
        public Vector3 move;
        /// <summary>マウスの移動量。x が右、y が上</summary>
        public Vector2 look;
        /// <summary>ホイールの回転量。正で前へ進む</summary>
        public float wheel;
        public bool fast;
    }

    /// <summary>フリーカメラの動き。UnityEngine のネイティブ呼び出しを使わず、テストから動かせるように保つ</summary>
    public static class FreeCameraMotion
    {
        public const float MaxPitch = 89f;
        public const float FastMultiplier = 4f;
        /// <summary>ホイール 1 目盛りで進む距離を、移動速度の何秒分にするか</summary>
        public const float WheelSeconds = 0.1f;

        private const double Deg2Rad = Math.PI / 180.0;
        private const double Rad2Deg = 180.0 / Math.PI;

        public static FreeCameraPose Step(FreeCameraPose pose, FreeCameraInput input, float deltaTime, float moveSpeed, float lookSpeed)
        {
            var yaw = pose.yaw + input.look.x * lookSpeed;
            var pitch = Clamp(pose.pitch - input.look.y * lookSpeed, -MaxPitch, MaxPitch);

            var forward = Forward(yaw, pitch);
            var right = Right(yaw);
            var move = ClampLength(input.move);
            var speed = moveSpeed * (input.fast ? FastMultiplier : 1f);

            var delta = (right * move.x + Vector3.up * move.y + forward * move.z) * (speed * deltaTime)
                + forward * (input.wheel * speed * WheelSeconds);

            return new FreeCameraPose { position = pose.position + delta, yaw = yaw, pitch = pitch };
        }

        public static Vector3 Forward(float yaw, float pitch)
        {
            var y = yaw * Deg2Rad;
            var p = pitch * Deg2Rad;
            var horizontal = Math.Cos(p);
            return new Vector3((float)(Math.Sin(y) * horizontal), (float)-Math.Sin(p), (float)(Math.Cos(y) * horizontal));
        }

        /// <summary>position から forward を向く姿勢。pitch は ±MaxPitch に収める</summary>
        public static FreeCameraPose PoseFrom(Vector3 position, Vector3 forward)
        {
            var horizontal = Math.Sqrt((double)forward.x * forward.x + (double)forward.z * forward.z);
            return new FreeCameraPose
            {
                position = position,
                yaw = (float)(Math.Atan2(forward.x, forward.z) * Rad2Deg),
                pitch = Clamp((float)(Math.Atan2(-forward.y, horizontal) * Rad2Deg), -MaxPitch, MaxPitch),
            };
        }

        private static Vector3 Right(float yaw)
        {
            var y = yaw * Deg2Rad;
            return new Vector3((float)Math.Cos(y), 0f, (float)-Math.Sin(y));
        }

        private static Vector3 ClampLength(Vector3 v)
        {
            var lengthSq = (double)v.x * v.x + (double)v.y * v.y + (double)v.z * v.z;
            return lengthSq > 1.0 ? v * (float)(1.0 / Math.Sqrt(lengthSq)) : v;
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
