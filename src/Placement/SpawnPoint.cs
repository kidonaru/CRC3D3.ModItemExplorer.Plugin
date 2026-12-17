using System.Collections.Generic;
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
            {
                // 深度に映らない Charactor 層の配置済みモデルはコライダーで拾う。
                if (distance < surfaceDistance.Value && hit.collider != null
                    && hit.collider.name == SelfModelPlacer.CollisionObjectName
                    && hit.collider.transform.parent?.gameObject.layer == SelfModelPlacer.ToLayer(ModelLayerType.Charactor))
                    return hit.point;
                distance = surfaceDistance.Value;
            }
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
        private static RaycastHit[] _hits = new RaycastHit[16];
        private static readonly List<Renderer> Renderers = new List<Renderer>();

        // ルートの向きを基準に、親の拡縮も含めた実寸で囲む。
        private static Bounds? ModelBounds(Transform root)
        {
            var toBox = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
            Bounds? bounds = null;
            root.GetComponentsInChildren(Renderers);
            foreach (var renderer in Renderers)
            {
                if (!renderer.enabled || renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    continue;
                if (!(renderer is SkinnedMeshRenderer) && renderer.GetComponent<MeshFilter>() == null)
                    continue;

                var matrix = toBox * renderer.localToWorldMatrix;
                var local = renderer.localBounds;
                var combined = bounds ?? new Bounds(matrix.MultiplyPoint3x4(local.center), Vector3.zero);
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                    combined.Encapsulate(matrix.MultiplyPoint3x4(corner));
                }
                bounds = combined;
            }
            Renderers.Clear();
            return bounds;
        }

        internal static void SnapMove(Transform root, Vector3 previous, bool isGizmoDrag = false)
        {
            if (!ConfigManager.instance.config.modelSnap) return;
            var delta = root.position - previous;
            var distance = delta.magnitude;
            if (distance == 0f) return;
            var bounds = ModelBounds(root);
            if (!bounds.HasValue) return;

            // 接している床や壁に沿って動けるよう、判定箱をわずかに縮める。
            const float inset = 0.005f;
            var half = Vector3.Max(bounds.Value.extents - Vector3.one * inset, Vector3.one * 0.0001f);
            var direction = delta / distance;
            var offset = root.rotation * bounds.Value.center;
            var center = previous + offset;
            // ギズモはドラッグ開始点からの累積移動先を返す。通り過ぎた障害物では止めない。
            var nearbyCount = isGizmoDrag ? OverlapBox(root.position + offset, half, root.rotation) : 0;
            if (isGizmoDrag && nearbyCount == 0) return;

            int count;
            while ((count = Physics.BoxCastNonAlloc(center - direction * inset, half, direction, _hits,
                root.rotation, distance + 3f * inset, Mask, QueryTriggerInteraction.Ignore)) == _hits.Length)
                System.Array.Resize(ref _hits, _hits.Length * 2);

            var limit = distance;
            for (var i = 0; i < count; i++)
            {
                var hit = _hits[i];
                // 移動開始時に重なっていた物からは抜け出せるようにする。
                if (hit.distance == 0f || hit.collider.transform.IsChildOf(root)) continue;
                if (isGizmoDrag && System.Array.IndexOf(_nearby, hit.collider, 0, nearbyCount) < 0) continue;
                var approach = -Vector3.Dot(direction, hit.normal);
                if (approach <= 0f) continue;
                var gap = SurfaceGap(center, bounds.Value.extents, root.rotation, hit);
                limit = Mathf.Min(limit, Mathf.Max(0f, gap / approach));
            }
            if (limit < distance)
                root.position = previous + direction * limit;
        }

        internal static BoxCollider CreateBox(GameObject root)
        {
            var bounds = ModelBounds(root.transform);
            if (!bounds.HasValue) return null;

            var box = root.AddComponent<BoxCollider>();
            box.enabled = false;
            box.isTrigger = true;
            box.center = bounds.Value.center;
            box.size = Vector3.Max(bounds.Value.size, Vector3.one * 0.0001f);
            return box;
        }

        private static float SurfaceGap(Vector3 center, Vector3 half, Quaternion rotation, RaycastHit hit)
        {
            var n = Quaternion.Inverse(rotation) * hit.normal;
            var radius = Vector3.Dot(half, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)));
            return Vector3.Dot(center - hit.point, hit.normal) - radius;
        }

        private static int OverlapBox(Vector3 center, Vector3 half, Quaternion rotation)
        {
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(center, half, _nearby, rotation,
                Mask, QueryTriggerInteraction.Ignore)) == _nearby.Length)
                System.Array.Resize(ref _nearby, _nearby.Length * 2);
            return count;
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
                position -= hit.normal * SurfaceGap(position + offset, half, rotation, hit);
            }

            // ComputePenetration は無効なコライダーを判定しない。
            box.enabled = true;
            try
            {
                for (var pass = 0; pass < 8; pass++)
                {
                    var count = OverlapBox(position + offset, half, rotation);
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
