using CrcMove;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CRC3D3.ModItemExplorer.Plugin
{
    internal static class DestinationGround
    {
        private static Scene _scene;

        public static bool Raycast(Ray ray, float distance, out RaycastHit hit)
        {
            if (Physics.Raycast(ray, out hit, distance, LayerMask.GetMask("BackGround"), QueryTriggerInteraction.Ignore))
                return true;

            if (!_scene.IsValid())
                CollectGround();
            return _scene.GetPhysicsScene().Raycast(ray.origin, ray.direction, out hit, distance);
        }

        // 本体の床判定がない地形を、歩行やカメラに干渉しない別シーンで調べる。
        private static void CollectGround()
        {
            _scene = SceneManager.CreateScene("ModItemExplorer.Ground", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            foreach (var bg in Object.FindObjectsOfType<MoveBG>())
            {
                var isGround = GroundFilter(bg.BGData?.uniqueName);
                if (isGround == null) continue;
                foreach (var filter in bg.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || !isGround(mesh.name)) continue;

                    var obj = new GameObject(mesh.name);
                    SceneManager.MoveGameObjectToScene(obj, _scene);
                    var source = filter.transform;
                    obj.transform.SetPositionAndRotation(source.position, source.rotation);
                    obj.transform.localScale = source.lossyScale;
                    obj.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        private static System.Predicate<string> GroundFilter(string area) => area switch
        {
            "Island" => mesh => mesh.StartsWith("crc_Island_Area", System.StringComparison.Ordinal),
            "Street" => mesh => mesh == "crc_Street_001" || mesh == "crc_Street_002",
            "EmpireStreet" => mesh => mesh == "crc_EmpireStreet_001",
            "CSMainStreet_Ground" => mesh => mesh == "crc_CSMainStreet_Ground",
            "CentralSquareC" => mesh => mesh == "crc_CentralSquareC_001",
            "SquarePark" => mesh => mesh == "crc_SquarePark_001",
            "AmusementAreaWest" => mesh => mesh == "crc_AmusementAreaWest_001",
            "AmusementArea" => mesh => mesh == "crc_AmusementArea_002",
            _ => null,
        };

        public static void Clear()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                SceneManager.UnloadSceneAsync(_scene);
            _scene = default;
        }
    }
}
