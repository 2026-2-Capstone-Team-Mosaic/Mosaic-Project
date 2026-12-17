using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>좌측 설비 창의 공통 테마, 크기 조정 및 런타임 컨트롤.</summary>
    public abstract class FacilityInspectorPanel : MonoBehaviour
    {
        [SerializeField] protected TMP_FontAsset font;
        [SerializeField] protected UiTheme theme;
        [SerializeField] protected Button closeButton;
        [SerializeField] protected Sprite topA, topB;
        protected static readonly Color ControlColor = new(0.21f, 0.26f, 0.32f);

        protected void OnRectTransformDimensionsChange()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (!canvas) return;
            float height = ((RectTransform)canvas.rootCanvas.transform).rect.height;
            float scale = Mathf.Clamp01((height - 180f) / ((RectTransform)transform).sizeDelta.y);
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        protected void Highlight(Image image, bool selected, bool dim = false)
        {
            image.color = selected ? theme.hazard : dim ? theme.panel2 : ControlColor;
            image.GetComponentInChildren<TMP_Text>(true).color = selected ? theme.hazardInk : dim ? theme.muted : theme.ink;
        }

        protected void Rule(float y) => Paint(transform, "Rule", 20, y, 340, 1, new Color(1, 1, 1, .14f));

        protected TMP_Text HeaderValue(Color color)
        {
            var label = Text(transform, "", 190, 12, 113, 36, 17, TextAlignmentOptions.Right);
            label.name = "HeaderValue";
            label.color = color;
            return label;
        }

        protected TMP_Text Detail(string caption, float y)
        {
            Text(transform, caption, 20, y, 136, 36, 19).color = theme.muted;
            return Text(transform, "", 156, y, 204, 36, 20, TextAlignmentOptions.Right);
        }

        protected Image Bar(Transform parent, string name, float y, Color color)
            => Paint(parent, name, 20, y, 340, 10, color);

        protected static void Segment(Image bar, int count, int total, int offset = 0)
        {
            float unit = total > 0 ? 340f / total : 0f;
            var rect = bar.rectTransform;
            rect.anchoredPosition = new Vector2(20 + unit * offset, rect.anchoredPosition.y);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, unit * count);
        }

        protected Button Control(Transform parent, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction click)
        {
            var image = Paint(parent, "Control", x, y, w, h, ControlColor);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Text(image.transform, label, 0, 0, w, h, 18, TextAlignmentOptions.Center);
            return button;
        }

        protected TMP_Text Text(Transform parent, string text, float x, float y, float w, float h, float size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = theme.ink;
            label.raycastTarget = false;
            label.alignment = alignment;
            label.text = text;
            return label;
        }

        protected static Image Paint(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        protected static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
