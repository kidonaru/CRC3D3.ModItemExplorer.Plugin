using System;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    public struct ModelLayerRowOption
    {
        /// <summary>行頭のラベル。null なら「レイヤー」</summary>
        public string label;
        public float labelWidth;
        /// <summary>行の高さ。0 なら 20</summary>
        public float height;
        /// <summary>ラベルのスタイル。null なら既定</summary>
        public GUIStyle labelStyle;
        public Func<ModelLayerType> getLayerType;
        public Action<ModelLayerType> setLayerType;
    }

    public static class ModelLayerRowDrawer
    {
        private static readonly ModelLayerType[] Types =
            { ModelLayerType.Default, ModelLayerType.Charactor };

        private static readonly string[] Names = { "Default", "Charactor" };

        public static readonly float ButtonWidth = 80f;

        public static void Draw(GUIView view, ModelLayerRowOption option)
        {
            var height = option.height > 0f ? option.height : 20f;

            view.BeginHorizontal();
            {
                view.DrawLabel(option.label ?? "レイヤー", option.labelWidth, height,
                    style: option.labelStyle);

                var current = option.getLayerType();
                for (var i = 0; i < Types.Length; i++)
                {
                    var layerType = Types[i];
                    view.DrawToggle(Names[i], current == layerType, ButtonWidth, height,
                        on => { if (on) option.setLayerType(layerType); });
                }
            }
            view.EndLayout();
        }
    }
}
