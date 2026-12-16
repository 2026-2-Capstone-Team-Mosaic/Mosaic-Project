using System.Collections.Generic;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    // Screen-space outlines stay legible when the camera pans or zooms.
    public sealed class ExpansionOverlay : MaskableGraphic
    {
        private ViewContext _ctx;
        private Camera _camera;
        private WarehouseEnvironmentView _environment;
        private readonly List<GridPos> _regions = new();
        private Matrix4x4 _projection;
        private GridPos? _hovered;

        private TextMeshProUGUI _hint;

        internal void Bind(ViewContext context, TMP_FontAsset font)
        {
            _ctx = context;
            _camera = Camera.main;
            _environment = context.Grid.GetComponent<WarehouseEnvironmentView>();
            raycastTarget = false;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
            rectTransform.SetAsFirstSibling();
            var panel = new GameObject("Expansion hint", typeof(RectTransform), typeof(Image));
            var background = panel.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color32(20, 27, 39, 235);
            var rect = background.rectTransform;
            rect.SetParent(rectTransform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 100f);
            rect.sizeDelta = new Vector2(740f, 46f);
            _hint = new GameObject("Controls", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _hint.rectTransform.SetParent(rect, false);
            _hint.rectTransform.sizeDelta = rect.sizeDelta;
            _hint.font = font;
            _hint.fontSize = 22;
            _hint.alignment = TextAlignmentOptions.Center;
            _hint.raycastTarget = false;
            _ctx.Session.Expansion.Changed += RebuildRegions;
            RebuildRegions();
        }

        private void RebuildRegions()
        {
            _regions.Clear();
            _projection = default;
            _regions.AddRange(_ctx.Session.Expansion.Available());
            SetVerticesDirty();
        }

        protected override void OnDestroy()
        {
            if (_ctx != null) _ctx.Session.Expansion.Changed -= RebuildRegions;
            base.OnDestroy();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (_ctx != null) RebuildRegions();
        }

        private void LateUpdate()
        {
            var projection = _camera.projectionMatrix * _camera.worldToCameraMatrix;
            if (_projection == projection && _hovered == _environment.Hovered) return;
            _projection = projection;
            _hovered = _environment.Hovered;
            var session = _ctx.Session;
            string area = "\uAD6C\uC5ED \uC120\uD0DD";
            if (_hovered.HasValue)
            {
                var size = session.Expansion.Size(_hovered.Value);
                int cost = session.Expansion.Cost(_hovered.Value);
                area = $"{size.X} x {size.Y} (+{size.X * size.Y}\uCE78)   \uBE44\uC6A9 {cost}";
                if (!session.Economy.CanAfford(cost)) area += "  <color=#FF8877>\uC794\uC561 \uBD80\uC871</color>";
            }
            _hint.text = $"<color=#FFD36F>{area}</color>    \uC794\uC561 {session.Economy.Money:0}    |    \uC88C\uD074\uB9AD \uD655\uC7A5    |    \uC6B0\uD074\uB9AD / ESC \uC885\uB8CC";
            SetVerticesDirty();
        }

        private Vector2 Project(Vector3 world)
        {
            var point = _camera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
            return local;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_ctx == null || !_camera) return;
            var expansion = _ctx.Session.Expansion;
            foreach (var region in _regions)
            {
                var size = expansion.Size(region);
                var center = _ctx.Grid.AreaCenter(expansion.Origin(region), size);
                var x = Vector3.right * ((size.X * 0.5f - 0.10f) * _ctx.Grid.CellSize);
                var z = Vector3.forward * ((size.Y * 0.5f - 0.10f) * _ctx.Grid.CellSize);
                var a = Project(center - x - z);
                var b = Project(center - x + z);
                var c = Project(center + x + z);
                var d = Project(center + x - z);
                bool hover = _environment.Hovered == region;
                Color32 accent = hover ? new Color32(109,255,190,255) : new Color32(255,211,111,255);
                Quad(vh, a,b,c,d, hover ? new Color32(14,180,130,35) : new Color32(20,32,49,130));
                Edge(vh,a,b,accent,hover);
                Edge(vh,b,c,accent,hover);
                Edge(vh,c,d,accent,hover);
                Edge(vh,d,a,accent,hover);
                var p = Project(center);
                float radius = Mathf.Clamp(Mathf.Min((a-b).magnitude,(a-d).magnitude)*0.18f,12f,24f);
                var ink = new Color32(20,31,44,255);
                for(int i=0;i<24;i++)
                {
                    float t = i * Mathf.PI / 12f;
                    float u = (i+1) * Mathf.PI / 12f;
                    var v = new Vector2(Mathf.Cos(t),Mathf.Sin(t));
                    var w = new Vector2(Mathf.Cos(u),Mathf.Sin(u));
                    Quad(vh,p,p+v*radius,p+w*radius,p,ink);
                    Quad(vh,p+v*radius,p+v*(radius+2),p+w*(radius+2),p+w*radius,accent);
                }
                Bar(vh,p,radius*0.52f,2,accent);
                Bar(vh,p,2,radius*0.52f,accent);
            }
        }

        private static void Bar(VertexHelper vh, Vector2 p, float x, float y, Color32 color)
        {
            Quad(vh,p+new Vector2(-x,-y),p+new Vector2(-x,y),p+new Vector2(x,y),p+new Vector2(x,-y),color);
        }

        private static void Edge(VertexHelper vh, Vector2 a, Vector2 b, Color32 color, bool solid)
        {
            int count = solid ? 1 : Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a,b)/16));
            var step = (b-a)/count;
            var normal = Vector2.Perpendicular(step.normalized) * (solid ? 2 : 1.4f);
            for (int i=0;i<count;i++)
            {
                var from = a + i*step;
                var to = from + step*(solid ? 1 : 0.62f);
                Quad(vh,from-normal,from+normal,to+normal,to-normal,color);
            }
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a,color,Vector2.zero);
            vh.AddVert(b,color,Vector2.zero);
            vh.AddVert(c,color,Vector2.zero);
            vh.AddVert(d,color,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);
            vh.AddTriangle(i,i+2,i+3);
        }
    }
}
