using System;
using System.IO;
using System.Linq;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ComResourcesTests
    {
        [Fact]
        public void 未対応の形式はオブジェクトを読む前に拒否する()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, new byte[48]);
                Assert.Throws<InvalidDataException>(() => new ComResourceFile(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [ComDataFact]
        public void 本体だけで背景と小道具とマイルーム家具の形状と画像を取得できる()
        {
            var resources = new ComResources(Environment.GetEnvironmentVariable("MIE_COM_DATA"));
            Assert.Equal(0, resources.Find("Prefab/存在しない小道具"));
            Assert.Equal(0, resources.Find("Prefab/p_kamihubuki_photo_ver"));
            foreach (var path in new[] { "BG/EmpireClub_Rotary", "Prefab/Odogu_WineGlass", "SceneCreativeRoom/Debug/Prefab/Mrc_Office_Obj_ShelfS" })
            {
                long id = resources.Find(path + "_for25");
                if (id == 0) id = resources.Find(path);
                Assert.NotEqual(0, id);
                var prefab = resources.ReadPrefab(id);
                Assert.NotEmpty(prefab.meshes);
                Assert.Contains(prefab.data.nodes, node => node.mesh >= 0 && node.materials.Length > 0);
                Assert.All(prefab.meshes, mesh =>
                {
                    Assert.NotEmpty(mesh.vertices);
                    Assert.Equal(mesh.vertices.Length, mesh.uv.Length);
                    Assert.NotEmpty(mesh.triangles.SelectMany(part => part));
                });
                Assert.Contains(prefab.textures, tex => tex.width > 0 && tex.height > 0 && tex.bytes.Length > 0);
            }
        }

        private sealed class ComDataFactAttribute : FactAttribute
        {
            public ComDataFactAttribute()
            {
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MIE_COM_DATA")))
                    Skip = "MIE_COM_DATA に COM3D2x64_Data を指定すると実行します。";
            }
        }
    }
}
