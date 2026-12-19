using System;
using System.Collections.Generic;
using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    // 재고가 같아 보여도 한 틱에 입고와 출고가 겹치면 품목별 수량은 달라질 수 있다.
    internal sealed class ItemComposition
    {
        private readonly UiTheme _theme;
        private readonly TMP_Text _label;
        private readonly Image[] _segments;
        private readonly int[] _current, _previous;
        private readonly StringBuilder _text = new();
        private ItemCatalog _catalog;
        private const float Width = 340f;

        public ItemComposition(UiTheme theme, TMP_Text label, Func<ItemType, Image> createBar)
        {
            _theme = theme;
            _label = label;
            _label.enableAutoSizing = true;
            _label.fontSizeMin = 12;
            _label.fontSizeMax = 19;
            int size = Enum.GetValues(typeof(ItemType)).Length;
            _segments = new Image[size];
            _current = new int[size];
            _previous = new int[size];
            for (int i = 0; i < size; i++)
            {
                _segments[i] = createBar((ItemType)i);
                _previous[i] = -1;
            }
        }

        public void Refresh(IReadOnlyList<Item> items, ItemCatalog catalog)
        {
            Array.Clear(_current, 0, _current.Length);
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null) continue; // 배열의 빈 칸
                _current[(int)item.Type]++;
                total++;
            }
            bool changed = _catalog != catalog;
            for (int i = 0; i < _current.Length; i++)
                if (_current[i] != _previous[i]) changed = true;
            if (!changed) return;
            _catalog = catalog;
            _text.Clear();
            float x = 20f;
            for (int i = 0; i < _segments.Length; i++)
            {
                int count = _previous[i] = _current[i];
                var rect = _segments[i].rectTransform;
                float width = total == 0 ? 0 : Width * count / total;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                x += width;
                if (count == 0) continue;
                var type = (ItemType)i;
                if (_text.Length > 0) _text.Append("  ");
                _text.Append($"<color={_theme.ItemHex(type)}>●</color> {catalog?.NameOf(type) ?? type.ToString()} {count}개");
            }
            _label.text = _text.ToString();
        }
    }
}
