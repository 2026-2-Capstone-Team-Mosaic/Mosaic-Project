using System.Collections.Generic;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    // 애니메이션에 보이는 칸 수와 관계없이 전체 출고 순서로 요약과 목록을 갱신한다.
    public abstract class StorageInspectorPanel : MonoBehaviour
    {
        protected abstract string PanelTitle { get; }
        protected abstract string FirstLabel { get; }
        protected abstract string FirstTag { get; }
        protected abstract int SlotCount { get; }
        protected virtual string SecondLabel => "입고 후 경과 시간";
        protected virtual string ThirdLabel => "남은 유통기한";
        protected virtual string InventoryColumns => "순서<pos=65>물품<pos=152>경과<pos=261>남은 기한";
        protected IReadOnlyList<Item> Stock => _stock;
        protected TMP_Text Operation => _action;
        [SerializeField] private Button closeButton;
        [SerializeField] protected Sprite topA, topB;

        public void Bind(SelectionModel selection) => closeButton.onClick.AddListener(selection.Clear);
        public abstract void Render(IItemContainer container, Direction facing = Direction.Right, float now = 0f);
        public abstract void Store(IItemContainer container, Item item, float now);
        public abstract void Discard(Item item);
        public abstract void Tick(IItemContainer container, float now);

        protected abstract string OverflowText(int count);
        protected abstract Vector2 MarkerPosition(int visible);

        [SerializeField] private TMP_FontAsset font;
        [SerializeField] protected UiTheme theme;
        public bool ShowLifetimes { get; set; } = true;

        private TMP_Text _title;
        public void SetPreview(bool active)
        {
            if (_title != null) _title.text = active ? PanelTitle + " <size=15>· 시연</size>" : PanelTitle;
        }

        private const int PageSize = 6;
        private const float Width = 340f;
        private readonly List<Item> _stock = new List<Item>(30);
        private readonly TMP_Text[] _rows = new TMP_Text[PageSize];
        private TMP_Text _marker, _action, _hidden, _capacity, _top, _age, _life, _countA, _countB;
        private TMP_Text _toggleLabel, _pageLabel;
        private Image _fill, _partA, _partB;
        private RectTransform _summary, _inventory;
        private Button _previous, _nextPage;
        private IItemContainer _container;
        private int _page;
        private float _now, _nextRefresh;
        private bool _expanded;

        protected void SyncPanel(IItemContainer container, IReadOnlyList<Item> items, float now, bool instant)
        {
            if (_summary == null) BuildPanel();
            if (_container != container || now < _now)
            {
                _container = container;
                _expanded = false;
                _page = 0;
                _nextRefresh = 0;
                _stock.Clear();
            }
            _now = now;
            int visible = Mathf.Min(items.Count, SlotCount);
            if (_marker.gameObject.activeSelf != (visible > 0)) _marker.gameObject.SetActive(visible > 0);
            if (visible > 0) _marker.rectTransform.anchoredPosition = MarkerPosition(visible);

            // 같은 프레임에 입출고가 겹치면 수량은 같아도 내용물이 달라진다.
            bool changed = _stock.Count != items.Count;
            for (int i = 0; !changed && i < items.Count; i++) changed = _stock[i] != items[i];
            if (changed)
            {
                _stock.Clear();
                for (int i = 0; i < items.Count; i++) _stock.Add(items[i]);
            }
            if (instant || changed || now >= _nextRefresh) Refresh();
        }

        private void Refresh()
        {
            _nextRefresh = _now + 0.2f;
            int n = _stock.Count;
            int a = 0;
            foreach (var item in _stock) if (item.Type == ItemType.A) a++;
            int capacity = _container.Capacity;
            float ratio = (float)n / capacity;
            _capacity.text = $"{n} / {capacity}";
            _fill.color = n == capacity ? theme.urgent : ratio >= 0.8f ? theme.hazard : theme.good;
            _fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Width * ratio);
            _hidden.text = n == 0 ? "비어 있음" : n > SlotCount ? OverflowText(n) : "";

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
                    string depth = index == 0 ? FirstTag : (index + 1).ToString();
                    row.text = $"{depth}<pos=65>{item.Label}<pos=152>{Age(item)}<pos=261>{Life(item)}";
                    row.color = item.Type == ItemType.A ? theme.typeA : theme.typeB;
                }
                return;
            }

            var top = n > 0 ? _stock[0] : null;
            _top.text = top?.Label ?? "-";
            _top.color = top == null ? theme.muted : top.Type == ItemType.A ? theme.typeA : theme.typeB;
            UpdateSummary(top, _age, _life, _now);
            _countA.text = $"A   {a}개";
            _countB.text = $"B   {n - a}개";
            _partB.gameObject.SetActive(n > 0);
            _partA.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, n == 0 ? 0 : Width * a / n);
        }

        protected virtual void UpdateSummary(Item top, TMP_Text second, TMP_Text third, float now)
        {
            second.text = top == null ? "-" : Age(top);
            third.text = top == null ? "-" : Life(top);
            third.color = ShowLifetimes && top != null && top.RemainingLife(now) <= 10 ? theme.urgent : theme.ink;
        }

        private string Age(Item item) => $"{Mathf.Max(0, Mathf.FloorToInt(_now - item.BornAt))}초";
        protected string Life(Item item) => ShowLifetimes && !float.IsInfinity(item.Lifetime) ? $"{Mathf.Max(0, Mathf.CeilToInt(item.RemainingLife(_now)))}초" : "없음";

        // 울트라와이드에서도 아래 HUD와 설치 툴바를 침범하지 않도록 왼쪽 위를 고정한다.
        protected void OnRectTransformDimensionsChange()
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
            _title = Label(transform, "Title", PanelTitle, 20, 12, 170, theme.ink, 24);
            _title.fontStyle = FontStyles.Bold;
            _action = Label(transform, "Operation", "", 190, 12, 113, theme.good, 18, true);
            Rule(transform, 58);
            _marker = Label(transform, "TopMarker", "─ " + FirstTag, 275, 0, 85, theme.hazard, 18);
            _hidden = Label(transform, "Hidden", "", 20, 342, Width, theme.muted, 17);
            _hidden.alignment = TextAlignmentOptions.Center;
            Rule(transform, 388);
            Label(transform, "CapacityLabel", "수용량", 20, 399, 130, theme.muted);
            _capacity = Label(transform, "Capacity", "", 180, 399, 180, theme.ink, 21, true);
            Bar(transform, "CapacityTrack", 445, theme.rule);
            _fill = Bar(transform, "CapacityFill", 445, theme.good);
            _summary = Rect(transform, "Summary", 0, 474, 380, 238);
            _top = Value("Top", FirstLabel, 0);
            _age = Value("Age", SecondLabel, 41);
            _life = Value("Life", ThirdLabel, 82);
            Rule(_summary, 132);
            Label(_summary, "Composition", "물품 구성", 20, 140, Width, theme.muted);
            Bar(_summary, "MixTrack", 185, theme.rule);
            _partB = Bar(_summary, "MixB", 185, theme.typeB);
            _partA = Bar(_summary, "MixA", 185, theme.typeA);
            _countA = Label(_summary, "CountA", "", 20, 200, 155, theme.typeA);
            _countB = Label(_summary, "CountB", "", 205, 200, 155, theme.typeB, 19, true);

            _inventory = Rect(transform, "Inventory", 0, 466, 380, 246);
            Label(_inventory, "Columns", InventoryColumns, 20, 0, Width, theme.muted, 16);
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

        protected static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        protected TMP_Text Label(Transform parent, string name, string text, float x, float y, float w,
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
