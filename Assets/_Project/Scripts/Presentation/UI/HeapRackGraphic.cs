using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    // 한 메시로 받침대와 레일을 그린다. 교환 경로가 바뀔 때만 다시 만든다.
    public sealed class HeapRackGraphic : MaskableGraphic
    {
        private static readonly Color32 Edge = new(87, 96, 106, 255);
        private static readonly Color32 Steel = new(32, 36, 42, 255);
        private static readonly Color32 Dark = new(18, 21, 26, 255);
        private static readonly Color32 Lamp = new(255, 190, 108, 255);
        private int _highlight = -1;

        public static Vector2 Dock(int index)
        {
            int columns = index == 0 ? 1 : index < 3 ? 2 : 4;
            float x = 190f + (index - columns + 1 - (columns - 1) * .5f) * (352f / columns);
            return new Vector2(x, index == 0 ? -128 : index < 3 ? -218 : -308);
        }

        public void Highlight(int child)
        {
            if (_highlight == child) return;
            _highlight = child;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(a, tint, Vector2.zero);
                mesh.AddVert(b, tint, Vector2.zero);
                mesh.AddVert(c, tint, Vector2.zero);
                mesh.AddVert(d, tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
            void Line(Vector2 a, Vector2 b, float width, Color32 tint)
            {
                var side = Vector2.Perpendicular(b - a).normalized * (width / 2);
                Quad(a + side, b + side, b - side, a - side, tint);
            }
            for (int child = 1; child < HeapPlayback.Visible; child++)
            {
                var start = Dock((child - 1) / 2) + new Vector2(child % 2 == 1 ? -20 : 20, -10);
                var end = Dock(child);
                Line(start, end, 7, Edge);
                Line(start, end, 5, Steel);
                if (child == _highlight) Line(start, end, 2, Lamp);
            }
            for (int i = 0; i < HeapPlayback.Visible; i++)
            {
                var center = Dock(i);
                var l = center + Vector2.left * 38;
                var r = center + Vector2.right * 38;
                var b = center + Vector2.down * 21;
                var t = center + Vector2.up * 21;
                var drop = Vector2.down * 7;
                Quad(l, t, r, b, Steel);
                Quad(l, b, b + drop, l + drop, Dark);
                Quad(b, r, r + drop, b + drop, Dark);
                var tint = i == _highlight || i == (_highlight - 1) / 2 ? Lamp : Edge;
                Line(l,t,1,Edge); Line(t,r,1,Edge);
                Line(l,b,1,tint); Line(b,r,1,tint);
                Line(l + drop,b + drop,1,Edge); Line(b + drop,r + drop,1,Edge);
                Line(l,l + drop,1,Edge); Line(r,r + drop,1,Edge);
                if (i != 0) continue;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var foot = center + Vector2.right * (sign * 38);
                    var head = foot + Vector2.up * 45;
                    var apex = center + Vector2.up * 63;
                    Line(foot, head, 7, Edge);
                    Line(foot, head, 5, Dark);
                    Line(head, apex, 5, Edge);
                    Line(head, apex, 3, Steel);
                    Line(head - Vector2.up * 8, head + Vector2.up * 4, 11, Edge);
                    Line(head - Vector2.up * 7, head + Vector2.up * 3, 9, Steel);
                    Line(head - Vector2.right * 2, head + Vector2.right * 2, 2, Lamp);
                }
            }
        }
    }
}
