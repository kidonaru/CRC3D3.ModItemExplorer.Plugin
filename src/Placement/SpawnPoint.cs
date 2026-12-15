using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class SpawnPoint
    {
        /// <summary>
        /// surfaceDistance は深度から求めた見えている面までの距離で、無ければ代わりに、ゲームが床や壁の判定に使う
        /// BackGround 層のコライダーと、プレイヤーの足の高さの水平面 (コライダーの無い床の代わり) に当てる
        /// </summary>
        public static Vector3 Default(float? surfaceDistance = null) => Target(surfaceDistance, out _);

        internal static Vector3 Target(float? surfaceDistance, out RaycastHit hit)
        {
            hit = default;
            var cameraMain = GameMain.MainCamera;
            if (cameraMain == null || cameraMain.camera == null)
                return Vector3.zero;

            // ViewportPointToRay の始点は近くのクリップ面にあるので、距離の起点をカメラの位置にそろえる
            var camera = cameraMain.camera;
            var ray = new Ray(camera.transform.position, camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)).direction);
            const float tolerance = 0.001f;
            var limit = surfaceDistance + tolerance ?? camera.farClipPlane;
            var distance = Physics.Raycast(ray, out hit, limit, Mask, QueryTriggerInteraction.Ignore)
                ? hit.distance : camera.farClipPlane;

            var player = PlayerMoveController.Instance;
            if (surfaceDistance.HasValue)
                distance = surfaceDistance.Value;
            else if (player != null
                && new Plane(Vector3.up, player.transform.position).Raycast(ray, out var floorDistance))
            {
                distance = Mathf.Min(distance, floorDistance);
            }
            if (Mathf.Abs(distance - hit.distance) > tolerance)
                hit = default;
            return ray.GetPoint(distance);
        }

        private static readonly int Mask = LayerMask.GetMask("BackGround");
        private static Collider[] _nearby = new Collider[16];

        internal static BoxCollider CreateBox(GameObject root)
        {
            // ルートが原点・無回転・等倍のうちに、モデル全体を囲む箱を求める。
            Bounds? bounds = null;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    continue;
                if (!(renderer is SkinnedMeshRenderer) && renderer.GetComponent<MeshFilter>() == null)
                    continue;

                var combined = bounds ?? renderer.bounds;
                combined.Encapsulate(renderer.bounds);
                bounds = combined;
            }
            if (!bounds.HasValue) return null;

            var box = root.AddComponent<BoxCollider>();
            box.enabled = false;
            box.isTrigger = true;
            box.center = bounds.Value.center;
            box.size = Vector3.Max(bounds.Value.size, Vector3.one * 0.0001f);
            return box;
        }

        internal static bool TryFit(BoxCollider box, RaycastHit hit)
        {
            var root = box.transform;
            var rotation = root.rotation;
            var half = box.size * (Mathf.Abs(root.localScale.x) * 0.5f);
            var offset = root.TransformVector(box.center);
            var position = root.position;
            if (hit.collider != null)
            {
                // 原点がモデルの外にある場合も、狙った面に箱の端を合わせる。
                var n = Quaternion.Inverse(rotation) * hit.normal;
                var radius = Vector3.Dot(half, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)));
                position += hit.normal * (radius - Vector3.Dot(position + offset - hit.point, hit.normal));
            }

            // ComputePenetration は無効なコライダーを判定しない。
            box.enabled = true;
            try
            {
                for (var pass = 0; pass < 8; pass++)
                {
                    int count;
                    while ((count = Physics.OverlapBoxNonAlloc(position + offset, half, _nearby, rotation,
                        Mask, QueryTriggerInteraction.Ignore)) == _nearby.Length)
                        System.Array.Resize(ref _nearby, _nearby.Length * 2);

                    var moved = false;
                    for (var i = 0; i < count; i++)
                    {
                        var other = _nearby[i];
                        var t = other.transform;
                        if (!Physics.ComputePenetration(box, position, rotation, other, t.position, t.rotation,
                            out var direction, out var distance) || distance <= 0.00001f) continue;

                        position += direction * (distance + 0.00001f);
                        moved = true;
                    }
                    if (!moved)
                    {
                        root.position = position;
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                box.enabled = false;
            }
        }
    }
}
