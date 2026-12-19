using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>실제 재고와 화면에 보인 물품을 대조해 입고, 자리 이동, 출고를 그린다.</summary>
    public abstract class StorageInspectorView : StorageInspectorPanel
    {
        [SerializeField] protected Image[] slots;
        [Tooltip("무채색 상자. 물건 색을 곱해 입힌다")]
        [SerializeField] private Sprite cargo;
        [Tooltip("맨 앞(꺼낼 차례) 상자. 무채색")]
        [SerializeField] private Sprite top;
        [Tooltip("물건 색(UiTheme.itemColors)")]
        [SerializeField] private UiTheme itemPalette;
        protected override int SlotCount => slots.Length;

        /// <summary>무채색 상자 그림. 쓰는 쪽에서 UiTheme.ItemColor를 곱해 입힌다.</summary>
        internal Sprite CargoIcon => cargo;

        protected abstract string InOperation { get; }
        protected abstract string OutOperation { get; }
        private float _actionUntil;
        private const float Duration = ArrayPlayback.ArrivalSeconds;
        protected abstract int ItemIndex(int slot, int count);
        protected abstract Vector2 Arrival(Vector2 target, bool incoming);
        protected abstract Vector2 ExitOffset { get; }
        protected abstract int ExitIndex { get; }
        protected virtual void Configure(Direction facing) { }
        protected virtual void UpdateLayout(int count) { }

        private struct Motion
        {
            public Item Item;
            public float Start;
            public Vector2 From;
            public float FromAlpha;
        }

        protected Vector2[] Anchors { get; private set; }
        private Motion[] _shown;
        private Motion[] _next;
        private Color[] _tints;

        private sealed class Exit
        {
            public Image Image;
            public float Start;
            public Vector2 From;
            public Color Tint;
        }

        // 여러 로봇이 같은 창고에서 연달아 꺼내도 이전 출고가 끝날 때까지 그림을 유지한다.
        private readonly List<Exit> _exits = new List<Exit>();

        // 창고를 열거나 전환할 때는 이미 있던 물건을 즉시 보여 준다.
        public override void Render(IItemContainer container, Direction facing = Direction.Right, float now = 0f)
        {
            if (Anchors == null)
            {
                Anchors = new Vector2[slots.Length];
                _shown = new Motion[slots.Length];
                _next = new Motion[slots.Length];
                _tints = new Color[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                    Anchors[i] = slots[i].rectTransform.anchoredPosition;
            }
            foreach (var exit in _exits) exit.Image.gameObject.SetActive(false);
            Configure(facing);
            Sync(container, now, null, true);
        }

        public override void Store(IItemContainer container, Item item, float now) => Sync(container, now, item, false);

        // 폐기는 출고와 구별한다. 같은 스텝에서 여러 물건이 만료될 수 있다.
        public override void Discard(Item item)
        {
            for (int i = 0; i < _shown.Length; i++)
                if (_shown[i].Item == item) _shown[i] = default;
        }

        // 로봇 수와 무관하게 창고에서 실제로 빠진 물건만 표시한다.
        // 표시 한도를 넘어 가려진 물건은 출고로 처리하지 않는다.
        private void AnimateRemovals(IReadOnlyList<Item> items, float now)
        {
            for (int i = slots.Length - 1; i >= 0; i--)
            {
                var item = _shown[i].Item;
                if (item == null || Contains(items, item)) continue;
                if (Stock.Count > 0 && Stock[0] == item) Flash(OutOperation, theme.hazard, now);
                var exit = AcquireExit();
                exit.Start = now;
                exit.From = slots[i].rectTransform.anchoredPosition;
                exit.Image.sprite = slots[i].sprite;
                exit.Tint = _tints[i];
                exit.Image.transform.localScale = slots[i].transform.localScale;
                exit.Image.transform.SetAsLastSibling();
                exit.Image.transform.SetSiblingIndex(ExitIndex);
                Place(exit.Image, exit.From, 1f, exit.Tint);
                exit.Image.gameObject.SetActive(true);
            }
        }

        private static bool Contains(IReadOnlyList<Item> items, Item item)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i] == item) return true;
            return false;
        }

        private Exit AcquireExit()
        {
            foreach (var exit in _exits)
                if (!exit.Image.gameObject.activeSelf) return exit;

            var image = Instantiate(slots[0], slots[0].transform.parent, false);
            image.name = "Outgoing";
            var created = new Exit { Image = image };
            _exits.Add(created);
            return created;
        }

        public override void Tick(IItemContainer container, float now)
        {
            Sync(container, now, null, false);
            foreach (var exit in _exits)
            {
                if (!exit.Image.gameObject.activeSelf) continue;
                float t = Mathf.Clamp01((now - exit.Start) / Duration);
                if (t >= 1f) exit.Image.gameObject.SetActive(false);
                else Place(exit.Image, exit.From + ExitOffset * t, 1f - t * t, exit.Tint);
            }
        }

        private void Sync(IItemContainer container, float now, Item incoming, bool instant)
        {
            // GetDisplayOrder가 같은 목록을 재사용하므로 물건 참조를 칸별로 보관한다.
            var items = container.GetDisplayOrder();
            if (!instant) AnimateRemovals(items, now);
            UpdateLayout(items.Count);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                int depth = ItemIndex(i, items.Count);
                bool occupied = depth >= 0;
                if (slot.gameObject.activeSelf != occupied) slot.gameObject.SetActive(occupied);
                _next[i] = default;
                if (!occupied) continue;

                var item = items[depth];
                slot.sprite = depth == 0 ? top : cargo;
                _tints[i] = ItemTint(item.Type);
                Vector2 target = Anchors[i];
                if (instant)
                    _next[i] = new Motion { Item = item, From = target, FromAlpha = 1f };
                else if (_shown[i].Item == item)
                    _next[i] = _shown[i];
                else
                    _next[i] = StartMotion(item, now, target, item == incoming);
            }

            // 모든 이전 위치를 읽은 뒤에만 칸을 이동한다.
            (_shown, _next) = (_next, _shown);
            for (int i = 0; i < slots.Length; i++)
            {
                var motion = _shown[i];
                if (motion.Item == null) continue;
                float t = Mathf.Clamp01((now - motion.Start) / Duration);
                float ease = 1f - (1f - t) * (1f - t);
                Place(slots[i], Vector2.Lerp(motion.From, Anchors[i], ease),
                    Mathf.Lerp(motion.FromAlpha, 1f, ease), _tints[i]);
            }
            SyncPanel(container, items, now, instant);
            if (instant) _actionUntil = 0;
            if (incoming != null) Flash(InOperation, theme.good, now);
            if (now >= _actionUntil) Operation.text = string.Empty;
        }

        private void Flash(string text, Color color, float now)
        {
            Operation.text = text;
            Operation.color = color;
            _actionUntil = now + .65f;
        }

        private Motion StartMotion(Item item, float now, Vector2 target, bool incoming)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (_shown[i].Item != item) continue;
                return new Motion { Item = item, Start = now,
                    From = slots[i].rectTransform.anchoredPosition, FromAlpha = slots[i].color.a };
            }
            return new Motion { Item = item, Start = now, From = Arrival(target, incoming) };
        }

        private Color ItemTint(ItemType type) => itemPalette != null ? itemPalette.ItemColor(type) : Color.white;

        private static void Place(Image image, Vector2 position, float alpha, Color tint)
        {
            image.rectTransform.anchoredPosition = position;
            tint.a = alpha;
            image.color = tint;
        }
    }
}
