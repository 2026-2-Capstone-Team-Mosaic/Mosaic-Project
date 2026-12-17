using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    // ToolBtn은 분류기 방향 버튼에도 쓰인다. 설치 도구에만 아이콘과 설명을 붙인다.
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class BuildToolButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private TMP_Text _label;
        private GameObject _tip;
        private bool _hovered;

        public void Configure(FacilityDefinition definition, bool playground)
        {
            var spec = definition.Spec;
            gameObject.name = spec.Id;
            Configure(playground ? spec.DisplayName : $"{spec.DisplayName}  <color=#FFCE65>{spec.BuildCost}원</color>",
                definition.Icon);
        }

        public void Configure(string caption, Sprite sprite, float iconSize = 54f)
        {
            var themed = GetComponent<ThemedButton>();
            if (themed != null) themed.SetStyle(ThemedButton.Style.Toolbar);

            _label = GetComponentInChildren<TMP_Text>();
            _label.raycastTarget = false;
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 11;
            _label.fontSizeMax = 15;
            _label.text = caption;

            // 아이콘이 없거나 모델을 렌더링할 수 없을 때는 이름이 그대로 보인다.
            if (sprite == null) return;
            var icon = AddImage("Icon");
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
            UseThumbnail();
        }

        public void UseThumbnail()
        {
            var background = AddImage("Tooltip");
            background.color = new Color(0.045f, 0.073f, 0.11f, 0.98f);
            var rect = background.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = Vector2.up * 16f;

            _label.rectTransform.SetParent(rect, false);
            _label.rectTransform.offsetMin = _label.rectTransform.offsetMax = Vector2.zero;
            _label.enableAutoSizing = false;
            _label.fontSize = 21;
            _label.alignment = TextAlignmentOptions.Midline;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            rect.sizeDelta = new Vector2(_label.GetPreferredValues(_label.text).x + 36f, 46f);
            _tip = background.gameObject;
            _tip.SetActive(_hovered);
        }

        private Image AddImage(string childName)
        {
            var child = new GameObject(childName, typeof(RectTransform), typeof(Image));
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            var image = child.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            if (_tip != null) _tip.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData) => HideTip();
        private void OnDisable() => HideTip();

        private void HideTip()
        {
            _hovered = false;
            if (_tip != null) _tip.SetActive(false);
        }
    }
}
