using System.IO;
using System.Xml.Serialization;
using Xunit;

namespace CRC3D3.ModItemExplorer.Plugin.Tests
{
    public class ModelPlacementPresetTests
    {
        [Fact]
        public void MissingOptionsHideSkyAndKeepCollision()
        {
            var serializer = new XmlSerializer(typeof(ModelPlacementPresetItem));
            using var reader = new StringReader("<ModelPlacementPresetItem />");
            var item = (ModelPlacementPresetItem)serializer.Deserialize(reader);
            Assert.False(item.skyVisible);
            Assert.True(item.collisionEnabled);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void RestoresSkyAndCollisionIndependently(bool sky, bool collision)
        {
            var preset = new ModelPlacementPreset();
            preset.items.Add(new ModelPlacementPresetItem { skyVisible = sky, collisionEnabled = collision });
            var serializer = new XmlSerializer(typeof(ModelPlacementPreset));
            using var stream = new MemoryStream();
            serializer.Serialize(stream, preset);
            stream.Position = 0;
            var restored = (ModelPlacementPreset)serializer.Deserialize(stream);
            var item = Assert.Single(restored.items);
            Assert.Equal(sky, item.skyVisible);
            Assert.Equal(collision, item.collisionEnabled);
        }
    }
}
