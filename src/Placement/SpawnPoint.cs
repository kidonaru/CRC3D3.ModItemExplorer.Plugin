using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class SpawnPoint
    {
        private static float MaxDistance => ConfigManager.instance.config.previewMaxDistance;

        /// <summary>
        /// 画面中心のレイ上の、最長距離までで最初に当たる点。当たらなければ最長距離の点。
        /// surfaceDistance は深度から求めた見えている面までの距離で、無ければ代わりに、ゲームが床や壁の判定に使う
        /// BackGround 層のコライダーと、プレイヤーの足の高さの水平面 (コライダーの無い床の代わり) に当てる
        /// </summary>
        public static Vector3 Default(float? surfaceDistance = null)
        {
            var cameraMain = GameMain.MainCamera;
            if (cameraMain == null || cameraMain.camera == null)
                return Vector3.zero;

            // ViewportPointToRay の始点は近くのクリップ面にあるので、距離の起点をカメラの位置にそろえる
            var camera = cameraMain.camera;
            var ray = new Ray(camera.transform.position, camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).direction);
            var distance = Mathf.Min(surfaceDistance ?? ColliderOrFloorDistance(ray), MaxDistance);
            return ray.GetPoint(distance);
        }

        private static float ColliderOrFloorDistance(Ray ray)
        {
            var distance = Physics.Raycast(ray, out var hit, MaxDistance, Mask, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : float.PositiveInfinity;

            var player = PlayerMoveController.Instance;
            if (player != null
                && new Plane(Vector3.up, player.transform.position).Raycast(ray, out var floorDistance))
            {
                distance = Mathf.Min(distance, floorDistance);
            }
            return distance;
        }

        private static int Mask => LayerMask.GetMask("BackGround");
    }
}
