using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>기본 모델의 형태를 나타내는 가벼운 벡터 아이콘. 별도 텍스처를 생성하지 않는다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GridTileIconGraphic : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField] private GridTileIconShape _shape;

        public void SetShape(GridTileIconShape shape)
        {
            if (_shape == shape) return;
            _shape = shape;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper helper)
        {
            helper.Clear();
            if (_shape == GridTileIconShape.None) return;
            if (_shape == GridTileIconShape.Stack)
            {
                for (int layer = 0; layer < 3; layer++)
                {
                    float y = -0.36f + layer * 0.25f;
                    Quad(helper, new Vector2(-0.36f, y), new Vector2(-0.36f, y + 0.16f),
                        new Vector2(0.36f, y + 0.16f), new Vector2(0.36f, y), 0.8f + layer * 0.15f);
                }
            }
            else if (_shape == GridTileIconShape.Conveyor)
            {
                Quad(helper, new Vector2(-0.46f, -0.27f), new Vector2(-0.46f, 0.27f),
                    new Vector2(0.46f, 0.27f), new Vector2(0.46f, -0.27f), 0.65f);
                for (int index = 0; index < 5; index++)
                {
                    float x = -0.35f + index * 0.17f;
                    Quad(helper, new Vector2(x, -0.19f), new Vector2(x, 0.19f),
                        new Vector2(x + 0.12f, 0.19f), new Vector2(x + 0.12f, -0.19f), 1.1f);
                }
            }
            else if (_shape == GridTileIconShape.Queue)
            {
                for (int index = 0; index < 3; index++)
                {
                    float x = -0.43f + index * 0.3f;
                    Quad(helper, new Vector2(x, -0.14f), new Vector2(x, 0.28f),
                        new Vector2(x + 0.22f, 0.28f), new Vector2(x + 0.22f, -0.14f), 0.8f + index * 0.15f);
                }
                Quad(helper, new Vector2(-0.43f, -0.37f), new Vector2(-0.43f, -0.31f),
                    new Vector2(0.33f, -0.31f), new Vector2(0.33f, -0.37f), 1.1f);
                Triangle(helper, new Vector2(0.3f, -0.46f), new Vector2(0.47f, -0.34f), new Vector2(0.3f, -0.22f), 1.1f);
            }
        }

        private Vector3 Point(Vector2 value)
        {
            Rect rect = rectTransform.rect;
            float size = Mathf.Min(rect.width, rect.height);
            return (Vector3)(rect.center + value * size);
        }

        private Color Tint(float amount) => new Color(color.r * amount, color.g * amount, color.b * amount, color.a);

        private void Triangle(UnityEngine.UI.VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, float tint)
        {
            int start = helper.currentVertCount;
            Color shade = Tint(tint);
            helper.AddVert(Point(a), shade, Vector2.zero);
            helper.AddVert(Point(b), shade, Vector2.zero);
            helper.AddVert(Point(c), shade, Vector2.zero);
            helper.AddTriangle(start, start + 1, start + 2);
        }

        private void Quad(UnityEngine.UI.VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float tint)
        {
            Triangle(helper, a, b, c, tint);
            Triangle(helper, a, c, d, tint);
        }

    }
}
