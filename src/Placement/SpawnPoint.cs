using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class SpawnPoint
    {
        private const float MaxDistance = 100f;
        private const float FallbackDistance = 1.5f;
        private const float RayStartHeight = 0.3f;
        private const float GroundSearchDepth = 2.5f;

        /// <summary>
        /// 画面中心から飛ばしたレイが最初に当たる点。当たる相手は、ゲームが床や壁の判定に使う BackGround 層のコライダーと、
        /// プレイヤーの足の高さの水平面 (コライダーの無い床の代わり)。
        /// どちらにも当たらなければカメラの前方 FallbackDistance の真下の地面
        /// </summary>
        public static Vector3 Default()
        {
            var cameraMain = GameMain.MainCamera;
            if (cameraMain == null || cameraMain.camera == null)
                return Vector3.zero;

            var ray = cameraMain.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var distance = MaxDistance;
            var found = false;
            if (Physics.Raycast(ray, out var hit, MaxDistance, Mask, QueryTriggerInteraction.Ignore))
            {
                distance = hit.distance;
                found = true;
            }

            var player = PlayerMoveController.Instance;
            if (player != null
                && new Plane(Vector3.up, player.transform.position).Raycast(ray, out var floorDistance)
                && floorDistance < distance)
            {
                distance = floorDistance;
                found = true;
            }

            return found ? ray.GetPoint(distance) : Ground(ray.GetPoint(FallbackDistance));
        }

        /// <summary>
        /// point から下へ BackGround 層のトリガーでないコライダーを探す。
        /// 探すのは GroundSearchDepth までで、見つからなければ point を返す
        /// </summary>
        private static Vector3 Ground(Vector3 point)
        {
            var origin = point + Vector3.up * RayStartHeight;
            return Physics.Raycast(origin, Vector3.down, out var hit, RayStartHeight + GroundSearchDepth, Mask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : point;
        }

        private static int Mask => LayerMask.GetMask("BackGround");
    }
}
