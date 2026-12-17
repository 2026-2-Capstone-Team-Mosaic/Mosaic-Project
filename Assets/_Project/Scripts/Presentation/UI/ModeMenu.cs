using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>게임 세션을 만들기 전에 메인 캔버스에서 한 번만 표시한다.</summary>
    [Serializable]
    public sealed class ModeMenu
    {
        [SerializeField] private Canvas canvas;
        [SerializeField] private UiTheme theme;
        [SerializeField] private TMP_FontAsset font;

        public void Show(Action<bool> start)
        {
            // 메뉴 뒤의 버튼으로 키보드 포커스가 이동하지 않게 한다.
            var hidden = new List<GameObject>();
            foreach (Transform child in canvas.transform)
            {
                if (!child.gameObject.activeSelf) continue;
                hidden.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }

            var root = Rect(canvas.transform, "ModeMenu", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.gameObject.AddComponent<Image>().color = theme.panel;

            var mark = Rect(root, "Mosaic", 0, 205, 100, 100);
            var tiles = new[] { theme.ink, theme.ink, theme.hazard, theme.typeA, theme.ink,
                theme.ink, theme.typeA, theme.typeB, theme.typeB };
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = Rect(mark, "Tile", (i % 3 - 1) * 36, (1 - i / 3) * 36, 30, 30);
                tile.gameObject.AddComponent<Image>().color = tiles[i];
            }
            Label(root, "MOSAIC", 87, 76, theme.ink).characterSpacing = 12;
            Choice(root, -48, "플레이그라운드", "벨트와 창고를 비용 제한 없이 자유롭게 배치해 보세요.", true, Choose);
            Choice(root, -188, "게임 시작", "하루씩 주문을 처리하며 물류 센터를 운영하세요.", false, Choose);

            void Choose(bool playground)
            {
                if (!root.gameObject.activeSelf) return;
                root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(root.gameObject);
                foreach (var obj in hidden) obj.SetActive(true);
                start(playground);
            }
        }

        private void Choice(Transform parent, float y, string title, string hint, bool playground, Action<bool> choose)
        {
            var rect = Rect(parent, title, 0, y, 620, 116);
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.fadeDuration = 0.08f;
            colors.normalColor = playground ? theme.hazard : theme.rule;
            colors.highlightedColor = Color.Lerp(colors.normalColor, Color.white, 0.16f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(colors.normalColor, Color.black, 0.2f);
            button.colors = colors;
            button.onClick.AddListener(() => choose(playground));
            Label(rect, title, 18, 32, playground ? theme.hazardInk : theme.ink);
            Label(rect, hint, -23, 20, playground ? theme.hazardInk : theme.muted);
        }

        private TMP_Text Label(Transform parent, string value, float y, int size, Color color)
        {
            var rect = Rect(parent, "Label", 0, y, 600, size * 1.4f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = size >= 32 ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
