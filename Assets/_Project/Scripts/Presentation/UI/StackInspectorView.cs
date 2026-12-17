using System.Collections.Generic;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>위쪽 여섯 칸은 애니메이션, 수량과 목록은 스택 전체를 기준으로 한다.</summary>
    public sealed class StackInspectorView : StorageInspectorView
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private UiTheme theme;
        /// <summary>이 물건의 남은 유통기한을 보일지. 비우면 전부 보인다.</summary>
        public System.Predicate<Item> ShowsLifetime { get; set; }
        /// <summary>물품 구성에 쓸 물건 이름. 비우면 종류 글자(A, B…).</summary>
        public ItemCatalog Items { get; set; }

        protected override float Duration => 0.28f;
        protected override Vector2 ExitOffset => Vector2.up * 32f;
        protected override int ExitIndex => slots[slots.Length - 1].transform.GetSiblingIndex() + 1;
        protected override int ItemIndex(int slot, int count) => Mathf.Min(slots.Length, count) - 1 - slot;
        protected override Vector2 Arrival(Vector2 target, bool incoming)
            => target + (incoming ? ExitOffset : Vector2.down * 8f);

        private const int PageSize = 6;
        private const float Width = 340f;
        private readonly List<Item> _stock = new List<Item>(30);
        private readonly TMP_Text[] _rows = new TMP_Text[PageSize];
        private TMP_Text _marker, _action, _hidden, _capacity, _top, _age, _life, _counts;
        private TMP_Text _toggleLabel, _pageLabel;
        private Image _fill;
        private Image[] _parts;
        private readonly int[] _typeCounts = new int[System.Enum.GetValues(typeof(ItemType)).Length];
        private readonly System.Text.StringBuilder _countText = new System.Text.StringBuilder();
        private RectTransform _summary, _inventory;
        private Button _previous, _nextPage;
        private IItemContainer _container;
        private int _page;
        private float _now, _actionUntil, _nextRefresh;
        private bool _expanded;

        protected override void OnRemoved(Item item, float now)
        {
            // 지정 상품을 중간에서 꺼내는 경우와 폐기는 POP으로 표시하지 않는다.
            if (_stock.Count > 0 && _stock[0] == item) Flash("POP", theme.hazard, now);
        }

        private void Flash(string operation, Color color, float now)
        {
            _action.text = operation;
            _action.color = color;
            _actionUntil = now + 0.65f;
        }

        protected override void OnSynced(IItemContainer container, IReadOnlyList<Item> items,
            Item incoming, float now, bool instant)
        {
            if (_summary == null) BuildPanel();
            if (_container != container || now < _now)
            {
                _container = container;
                _expanded = false;
                _page = 0;
                _nextRefresh = 0;
                _actionUntil = 0;
                _stock.Clear();
            }
            _now = now;
            if (instant) _actionUntil = 0;
            if (incoming != null) Flash("PUSH", theme.good, now);
            if (now >= _actionUntil) _action.text = string.Empty;

            int visible = Mathf.Min(items.Count, slots.Length);
            if (_marker.gameObject.activeSelf != (visible > 0)) _marker.gameObject.SetActive(visible > 0);
            if (visible > 0)
            {
                float y = slots[visible - 1].rectTransform.anchoredPosition.y;
                _marker.rectTransform.anchoredPosition = new Vector2(275, y + 22);
            }

            // 같은 프레임에 입출고가 겹치면 수량은 같아도 내용물이 달라진다.
            bool changed = _stock.Count != items.Count;
            for (int i = 0; !changed && i < items.Count; i++) changed = _stock[i] != items[i];
            if (changed)
            {
                _stock.Clear();
                for (int i = 0; i < items.Count; i++) _stock.Add(items[i]);
            }
            if (changed || now >= _nextRefresh) Refresh();
        }

        private void Refresh()
        {
            _nextRefresh = _now + 0.2f;
            int n = _stock.Count;
            System.Array.Clear(_typeCounts, 0, _typeCounts.Length);
            foreach (var item in _stock) _typeCounts[(int)item.Type]++;
            int capacity = _container.Capacity;
            float ratio = (float)n / capacity;
            _capacity.text = $"{n} / {capacity}";
            _fill.color = n == capacity ? theme.urgent : ratio >= 0.8f ? theme.hazard : theme.good;
            _fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Width * ratio);
            _hidden.text = n == 0 ? "비어 있음" : n > slots.Length ? $"아래에 {n - slots.Length}개 더 있음" : "";

            _summary.gameObject.SetActive(!_expanded);
            _inventory.gameObject.SetActive(_expanded);
            _toggleLabel.text = _expanded ? "요약으로 돌아가기" : "전체 재고 보기";
            if (_expanded)
            {
                int pages = Mathf.Max(1, (n + PageSize - 1) / PageSize);
                _page = Mathf.Clamp(_page, 0, pages - 1);
                _previous.interactable = _page > 0;
                _nextPage.interactable = _page + 1 < pages;
                _pageLabel.text = $"{_page + 1} / {pages}";
                for (int i = 0; i < PageSize; i++)
                {
                    int index = _page * PageSize + i;
                    var row = _rows[i];
                    if (index >= n) { row.text = ""; continue; }
                    var item = _stock[index];
                    string depth = index == 0 ? "TOP" : (index + 1).ToString();
                    row.text = $"{depth}<pos=65>{item.Label}<pos=152>{Age(item)}<pos=261>{Life(item)}";
                    row.color = theme.ItemColor(item.Type);
                }
                return;
            }

            var top = n > 0 ? _stock[0] : null;
            _top.text = top?.Label ?? "-";
            _top.color = top == null ? theme.muted : theme.ItemColor(top.Type);
            _age.text = top == null ? "-" : Age(top);
            _life.text = top == null ? "-" : Life(top);
            _life.color = top != null && Expires(top) && top.RemainingLife(_now) <= 10 ? theme.urgent : theme.ink;
            RefreshComposition(n);
        }

        // 물품 구성: 들어 있는 물건만 "● 도서 20개  ● 장난감 10개", 막대도 물건 수만큼 색 칸으로 나눈다.
        private void RefreshComposition(int n)
        {
            _countText.Clear();
            float x = 0f;
            for (int t = 0; t < _typeCounts.Length; t++)
            {
                var part = _parts[t];
                int count = _typeCounts[t];
                part.gameObject.SetActive(count > 0);
                if (count == 0) continue;
                var type = (ItemType)t;
                float w = Width * count / n;
                part.rectTransform.anchoredPosition = new Vector2(20 + x, part.rectTransform.anchoredPosition.y);
                part.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
                x += w;
                if (_countText.Length > 0) _countText.Append("   ");
                string name = Items != null ? Items.NameOf(type) : type.ToString();
                _countText.Append($"<color={theme.ItemHex(type)}>●</color> {name} {count}개");
            }
            _counts.text = _countText.ToString();
        }

        private string Age(Item item) => $"{Mathf.Max(0, Mathf.FloorToInt(_now - item.BornAt))}초";
        private string Life(Item item) => Expires(item) ? $"{Mathf.Max(0, Mathf.CeilToInt(item.RemainingLife(_now)))}초" : "없음";
        private bool Expires(Item item) => ShowsLifetime == null || ShowsLifetime(item);

        // 울트라와이드에서도 아래 HUD와 설치 툴바를 침범하지 않도록 왼쪽 위를 고정한다.
        private void OnRectTransformDimensionsChange()
        {
            var rect = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || rect.rect.height <= 0) return;
            float height = ((RectTransform)canvas.rootCanvas.transform).rect.height;
            if (height <= 0) return;
            float scale = Mathf.Clamp01((height - 180f) / rect.rect.height);
            rect.localScale = new Vector3(scale, scale, 1f);
        }

        private void BuildPanel()
        {
            OnRectTransformDimensionsChange();
            Label(transform, "Title", "스택 창고", 20, 12, 200, theme.ink, 24).fontStyle = FontStyles.Bold;
            _action = Label(transform, "Operation", "", 215, 12, 88, theme.good, 18, true);
            Rule(transform, 58);
            _marker = Label(transform, "TopMarker", "─ TOP", 275, 0, 85, theme.hazard, 18);
            _hidden = Label(transform, "Hidden", "", 20, 342, Width, theme.muted, 17);
            _hidden.alignment = TextAlignmentOptions.Center;
            Rule(transform, 388);
            Label(transform, "CapacityLabel", "수용량", 20, 399, 130, theme.muted);
            _capacity = Label(transform, "Capacity", "", 180, 399, 180, theme.ink, 21, true);
            Bar(transform, "CapacityTrack", 445, theme.rule);
            _fill = Bar(transform, "CapacityFill", 445, theme.good);
            _summary = Rect(transform, "Summary", 0, 474, 380, 238);
            _top = Value("Top", "최상단 물품", 0);
            _age = Value("Age", "입고 후 경과 시간", 41);
            _life = Value("Life", "남은 유통기한", 82);
            Rule(_summary, 132);
            Label(_summary, "Composition", "물품 구성", 20, 140, Width, theme.muted);
            Bar(_summary, "MixTrack", 185, theme.rule);
            _parts = new Image[_typeCounts.Length];
            for (int t = 0; t < _parts.Length; t++)
                _parts[t] = Bar(_summary, $"Mix{(ItemType)t}", 185, theme.ItemColor((ItemType)t));
            _counts = Label(_summary, "Counts", "", 20, 200, Width, theme.ink);
            // 물건 종류가 많아도 한 줄에 들어가게 글자를 줄인다.
            _counts.enableAutoSizing = true;
            _counts.fontSizeMin = 13;
            _counts.fontSizeMax = 19;

            _inventory = Rect(transform, "Inventory", 0, 466, 380, 246);
            Label(_inventory, "Columns", "순서<pos=65>물품<pos=152>경과<pos=261>남은 기한", 20, 0, Width, theme.muted, 16);
            for (int i = 0; i < PageSize; i++)
                _rows[i] = Label(_inventory, $"Row{i}", "", 20, 30 + 29 * i, Width, theme.ink, 18);
            _previous = Control(_inventory, "Previous", "이전", 20, 207, 90, () => { _page--; Refresh(); });
            _nextPage = Control(_inventory, "Next", "다음", 270, 207, 90, () => { _page++; Refresh(); });
            _pageLabel = Label(_inventory, "Page", "", 110, 210, 160, theme.ink, 17);
            _pageLabel.alignment = TextAlignmentOptions.Center;
            var toggle = Control(transform, "ToggleInventory", "", 20, 730, Width, () =>
            {
                _expanded = !_expanded;
                _page = 0;
                Refresh();
            });
            _toggleLabel = toggle.GetComponentInChildren<TMP_Text>(true);
        }

        private TMP_Text Value(string name, string caption, float y)
        {
            Label(_summary, name + "Label", caption, 20, y, 200, theme.muted);
            return Label(_summary, name, "", 220, y, 140, theme.ink, 20, true);
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private TMP_Text Label(Transform parent, string name, string text, float x, float y, float w,
            Color color, float size = 19, bool right = false)
        {
            var label = Rect(parent, name, x, y, w, 36).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = text;
            return label;
        }

        private static Image Bar(Transform parent, string name, float y, Color color, float height = 10)
        {
            var bar = Rect(parent, name, 20, y, Width, height).gameObject.AddComponent<Image>();
            bar.raycastTarget = false;
            bar.color = color;
            return bar;
        }

        private static void Rule(Transform parent, float y)
            => Bar(parent, "Rule", y, new Color(1, 1, 1, 0.14f), 1);

        private Button Control(Transform parent, string name, string caption, float x, float y, float width,
            UnityEngine.Events.UnityAction click)
        {
            var rect = Rect(parent, name, x, y, width, 42);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.23f, 0.29f, 0.36f, 0.88f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Label(rect, "Label", caption, 0, 3, width, theme.ink, 18).alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
