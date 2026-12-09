using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 選択中の配置のマテリアルの _Color を、元の色と緑の間で往復させる。
    /// 選択、中身 (Content)、有効かどうかのどれかが変わったら、書き換えた色をすぐ元の値に戻す
    /// </summary>
    internal sealed class SelectionHighlight
    {
        public static readonly Color HighlightColor = new Color(0.4f, 1f, 0.4f, 1f);
        public const float Period = 1.2f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly PlacementManager _placements;
        private readonly List<KeyValuePair<Material, Color>> _originals = new List<KeyValuePair<Material, Color>>();
        private ModelInstance _content;
        private bool _enabled;

        public SelectionHighlight(PlacementManager placements)
        {
            _placements = placements;
            _placements.SelectionChanged += Sync;
            _placements.Changed += Sync;
        }

        /// <summary>false にすると色を戻して止まる</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                _enabled = value;
                Sync();
            }
        }

        /// <summary>今光らせているマテリアルと、その元の色</summary>
        internal IReadOnlyList<KeyValuePair<Material, Color>> Originals => _originals;

        /// <summary>毎フレーム呼ぶ</summary>
        public void Update()
        {
            Sync();
            if (_content == null)
                return;
            var t = (Mathf.Sin(Time.time * 2f * Mathf.PI / Period) + 1f) * 0.5f;
            foreach (var pair in _originals)
            {
                if (pair.Key == null)
                    continue;
                var color = Color.Lerp(pair.Value, HighlightColor, t);
                color.a = pair.Value.a;
                pair.Key.SetColor(ColorId, color);
            }
        }

        public void Dispose()
        {
            _placements.SelectionChanged -= Sync;
            _placements.Changed -= Sync;
            Enabled = false;
        }

        private void Sync()
        {
            var content = _enabled ? _placements.Find(_placements.SelectedId)?.Content : null;
            if (content == _content)
                return;
            Restore();
            _content = content;
            if (content == null)
                return;
            foreach (var material in content.Materials)
            {
                if (material != null && material.HasProperty(ColorId))
                    _originals.Add(new KeyValuePair<Material, Color>(material, material.GetColor(ColorId)));
            }
        }

        private void Restore()
        {
            foreach (var pair in _originals)
            {
                if (pair.Key != null)
                    pair.Key.SetColor(ColorId, pair.Value);
            }
            _originals.Clear();
            _content = null;
        }
    }
}
