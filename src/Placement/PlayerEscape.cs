using System.Linq;
using CrcMove.Controller;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class PlayerEscape
    {
        private static PlayerMoveController FieldPlayer
        {
            get
            {
                var player = PlayerMoveController.Instance;
                return player != null && player.isActiveAndEnabled && player.IsFieldCameraMode
                    && !player.inElevatorNow && player.CharacterController != null
                    && player.CharacterController.enabled ? player : null;
            }
        }

        public static bool CanEscape => FieldPlayer != null;

        private static readonly Collider[] obstacles = new Collider[16];

        public static bool TryMoveTo(Ray ray, float distance, bool previewOnly = false)
        {
            var player = FieldPlayer;
            if (player == null) return false;

            if (!previewOnly) Physics.SyncTransforms();
            if (!Physics.Raycast(ray, out var hit, distance, LayerMask.GetMask("BackGround"), QueryTriggerInteraction.Ignore)
                || hit.normal.y < 0.9f)
                return false;

            var body = player.CharacterController;
            var radius = body.bounds.extents.x + body.skinWidth;
            var bottom = hit.point + Vector3.up * (radius + 0.06f);
            var top = hit.point + Vector3.up * (body.bounds.size.y - radius + body.skinWidth);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, obstacles,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == obstacles.Length) return false;
            for (int i = 0; i < count; i++)
            {
                if (!obstacles[i].transform.IsChildOf(player.transform))
                    return false;
            }

            if (!previewOnly) Move(player, hit.point);
            return true;
        }

        private static void Move(PlayerMoveController player, Vector3 floor)
        {
            player.SetPos(floor + Vector3.up * player.CharacterController.skinWidth);
            Physics.SyncTransforms();
        }

        public static bool TryEscape()
        {
            var player = FieldPlayer;
            if (player == null) return false;

            Physics.SyncTransforms();
            var body = player.CharacterController;
            var origin = player.transform.position;
            var groundMask = LayerMask.GetMask("BackGround");
            var clearance = body.bounds.extents.x * 2f;
            var height = body.bounds.size.y;
            const int directions = 16;
            for (int distance = 2; distance <= 32; distance += 2)
            {
                for (int i = 0; i < directions; i++)
                {
                    var offset = Quaternion.Euler(0, i * (360f / directions), 0) * Vector3.forward * distance;
                    var start = origin + offset + Vector3.up * 3f;
                    if (!Physics.Raycast(start, Vector3.down, out var hit, 8f, groundMask, QueryTriggerInteraction.Ignore)
                        || hit.normal.y < 0.9f || hit.collider.name == SelfModelPlacer.CollisionObjectName)
                        continue;

                    const float openRadius = 3f;
                    var floorSize = hit.collider.bounds.size;
                    if (Mathf.Min(floorSize.x, floorSize.z) < openRadius)
                        continue;
                    var nearby = Physics.OverlapSphere(hit.point + Vector3.up, openRadius, groundMask, QueryTriggerInteraction.Ignore);
                    if (nearby.Any(c => c != hit.collider))
                        continue;

                    var bottom = hit.point + Vector3.up * (clearance + 0.1f);
                    var top = hit.point + Vector3.up * (height - clearance + 0.1f);
                    if (Physics.CheckCapsule(bottom, top, clearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;

                    Move(player, hit.point);
                    FreeCameraManager.instance.Focus(body.bounds);
                    return true;
                }
            }
            return false;
        }
    }
}
