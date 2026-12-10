using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class SpawnPoint
    {
        private const float FrontDistance = 1.5f;
        private const float WallMargin = 0.1f;
        private const float RayStartHeight = 0.3f;
        private const float GroundSearchDepth = 2.5f;

        /// <summary>
        /// カメラの注視点の真下の地面。注視点は、フリーカメラの間はその注視点、ゲームのカメラが対象を回っている間は targetPosition、
        /// 一人称などで回っていない間は視線の先 (壁があればその手前)。地面が見つからなければ注視点そのもの
        /// </summary>
        public static Vector3 Default()
        {
            var cameraMain = GameMain.MainCamera;
            if (cameraMain == null || cameraMain.camera == null)
                return Vector3.zero;
            var lookAt = FreeCameraManager.instance.pivot
                ?? (cameraMain.cameraType == CameraMain.CameraType.Target
                    ? cameraMain.targetPosition
                    : InFront(cameraMain.camera.transform));
            return Ground(lookAt);
        }

        /// <summary>
        /// point から下へ、ゲームが床の判定に使う BackGround 層のトリガーでないコライダーを探す。
        /// 探すのは GroundSearchDepth までで、見つからなければ point を返す
        /// </summary>
        internal static Vector3 Ground(Vector3 point)
        {
            var origin = point + Vector3.up * RayStartHeight;
            return Physics.Raycast(origin, Vector3.down, out var hit, RayStartHeight + GroundSearchDepth, Mask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : point;
        }

        private static Vector3 InFront(Transform eye)
        {
            return Physics.Raycast(eye.position, eye.forward, out var hit, FrontDistance, Mask, QueryTriggerInteraction.Ignore)
                ? hit.point - eye.forward * WallMargin
                : eye.position + eye.forward * FrontDistance;
        }

        private static int Mask => LayerMask.GetMask("BackGround");
    }
}
