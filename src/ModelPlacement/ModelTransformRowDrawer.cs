using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public static class ModelTransformRowDrawer
    {
        /// <summary>ドラッグラベルの感度 (1px あたりの増減量)</summary>
        public const float PositionSensitivity = 0.01f;
        public const float RotationSensitivity = 1f;
        public const float ScaleSensitivity = 0.01f;

        private const float ScaleLinkEpsilon = 0.0001f;

        private static bool _scaleLinked = false;

        private static SelfModelPlacer placer => SelfModelPlacer.instance;

        public static void Draw(
            GUIView view,
            StudioModelStatWrapper model,
            GameObject go,
            float labelWidth,
            float rowHeight,
            GUIStyle labelStyle = null)
        {
            var cache = view.GetTransformCache(go.transform);

            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "位置",
                labelWidth = labelWidth,
                labelStyle = labelStyle,
                height = rowHeight,
                dragSensitivity = PositionSensitivity,
                value = cache.position,
                onChanged = value => ApplyPosition(cache, value),
                onReset = () => ApplyPosition(cache, Vector3.zero),
            });

            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "回転",
                labelWidth = labelWidth,
                labelStyle = labelStyle,
                height = rowHeight,
                dragSensitivity = RotationSensitivity,
                value = placer.GetEulerAngles(model),
                onChanged = value => placer.SetEulerAngles(model, value),
                onReset = () => placer.SetEulerAngles(model, Vector3.zero),
            });

            view.DrawVector3Row(new GUIView.Vector3RowOption
            {
                label = "拡縮",
                labelWidth = labelWidth,
                labelStyle = labelStyle,
                height = rowHeight,
                dragSensitivity = ScaleSensitivity,
                value = cache.scale,
                onChangedAxis = (value, index) => ApplyScale(cache, value, index),
                onReset = () => { cache.scale = Vector3.one; cache.Apply(); },
                linkIcon = PluginInfo.LinkIconTexture,
                linked = _scaleLinked,
                onLinkChanged = value => _scaleLinked = value,
            });
        }

        private static void ApplyPosition(TransformCache cache, Vector3 value)
        {
            var target = cache.source;
            var previous = target.position;
            target.localPosition = value;
            SpawnPoint.SnapMove(target, previous);
            cache.position = target.localPosition;
        }

        private static void ApplyScale(TransformCache cache, Vector3 value, int index)
        {
            if (_scaleLinked)
            {
                var oldValue = cache.scale[index];
                if (Mathf.Abs(oldValue) > ScaleLinkEpsilon)
                {
                    value = cache.scale * (value[index] / oldValue);
                }
                else
                {
                    value = Vector3.one * value[index];
                }
            }

            cache.scale = value;
            cache.Apply();
        }
    }
}
