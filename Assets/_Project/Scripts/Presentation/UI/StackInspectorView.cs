using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>창고 그림의 앞·뒤 골격 사이에 스택 상단의 물품을 아래부터 그린다.</summary>
    public sealed class StackInspectorView : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [Tooltip("아래에서 위로 배치한 물품 칸")]
        [SerializeField] private Image[] slots;
        [SerializeField] private Sprite cargoA;
        [SerializeField] private Sprite cargoB;
        [SerializeField] private Sprite topA;
        [SerializeField] private Sprite topB;

        public void Bind(SelectionModel selection)
        {
            closeButton.onClick.AddListener(selection.Clear);
        }

        private const float Duration = 0.28f;
        private const float Lift = 64f;

        private struct Motion
        {
            public Item Item;
            public float Start;
            public float FromY;
            public float FromAlpha;
        }

        private Vector2[] _anchors;
        private Motion[] _shown;
        private Motion[] _next;

        private sealed class Exit
        {
            public Image Image;
            public float Start;
            public float FromY;
        }

        // 여러 로봇이 같은 창고에서 연달아 꺼내도 이전 출고가 끝날 때까지 그림을 유지한다.
        private readonly List<Exit> _exits = new List<Exit>();

        // 창고를 열거나 전환할 때는 이미 있던 물건을 즉시 보여 준다.
        public void Render(StackContainer stack)
        {
            if (_anchors == null)
            {
                _anchors = new Vector2[slots.Length];
                _shown = new Motion[slots.Length];
                _next = new Motion[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                    _anchors[i] = slots[i].rectTransform.anchoredPosition;
            }
            foreach (var exit in _exits) exit.Image.gameObject.SetActive(false);
            Sync(stack, 0f, null, true);
        }

        public void Store(StackContainer stack, Item item, float now) => Sync(stack, now, item, false);

        // 폐기는 출고와 구별한다. 같은 스텝에서 여러 물건이 만료될 수 있다.
        public void Discard(Item item)
        {
            for (int i = 0; i < _shown.Length; i++)
                if (_shown[i].Item == item) _shown[i] = default;
        }

        // 로봇 수와 무관하게 창고에서 실제로 빠진 물건만 표시한다.
        // 7번째 입고로 화면 아래에 가려진 물건도 재고에는 남아 있다.
        private void AnimateRemovals(IReadOnlyList<Item> items, float now)
        {
            for (int i = slots.Length - 1; i >= 0; i--)
            {
                var item = _shown[i].Item;
                if (item == null || Contains(items, item)) continue;
                var exit = AcquireExit();
                exit.Start = now;
                exit.FromY = slots[i].rectTransform.anchoredPosition.y;
                exit.Image.sprite = slots[i].sprite;
                exit.Image.transform.SetSiblingIndex(slots[slots.Length - 1].transform.GetSiblingIndex() + 1);
                Place(exit.Image, exit.FromY, 1f);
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

            var image = Instantiate(slots[0], transform, false);
            image.name = "Outgoing";
            var created = new Exit { Image = image };
            _exits.Add(created);
            return created;
        }

        public void Tick(StackContainer stack, float now)
        {
            Sync(stack, now, null, false);
            foreach (var exit in _exits)
            {
                if (!exit.Image.gameObject.activeSelf) continue;
                float t = Mathf.Clamp01((now - exit.Start) / Duration);
                if (t >= 1f) exit.Image.gameObject.SetActive(false);
                else Place(exit.Image, exit.FromY + Lift * t, 1f - t * t);
            }
        }

        private void Sync(StackContainer stack, float now, Item incoming, bool instant)
        {
            // GetDisplayOrder가 같은 목록을 재사용하므로 물건 참조를 칸별로 보관한다.
            var items = stack.GetDisplayOrder();
            if (!instant) AnimateRemovals(items, now);
            int visible = Mathf.Min(slots.Length, items.Count);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                bool occupied = i < visible;
                if (slot.gameObject.activeSelf != occupied) slot.gameObject.SetActive(occupied);
                _next[i] = default;
                if (!occupied) continue;

                int depth = visible - 1 - i;
                var item = items[depth];
                bool isA = item.Type == ItemType.A;
                slot.sprite = depth == 0 ? (isA ? topA : topB) : (isA ? cargoA : cargoB);
                float y = _anchors[i].y;
                if (instant)
                    _next[i] = new Motion { Item = item, FromY = y, FromAlpha = 1f };
                else if (_shown[i].Item == item)
                    _next[i] = _shown[i];
                else
                    _next[i] = StartMotion(item, now, y, item == incoming);
            }

            // 모든 이전 위치를 읽은 뒤에만 칸을 이동한다. 7번째 입고부터는 창이 한 칸씩 밀린다.
            (_shown, _next) = (_next, _shown);
            for (int i = 0; i < visible; i++)
            {
                var motion = _shown[i];
                float t = Mathf.Clamp01((now - motion.Start) / Duration);
                float ease = 1f - (1f - t) * (1f - t);
                Place(slots[i], Mathf.Lerp(motion.FromY, _anchors[i].y, ease),
                    Mathf.Lerp(motion.FromAlpha, 1f, ease));
            }
        }

        private Motion StartMotion(Item item, float now, float y, bool incoming)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (_shown[i].Item != item) continue;
                return new Motion { Item = item, Start = now,
                    FromY = slots[i].rectTransform.anchoredPosition.y, FromAlpha = slots[i].color.a };
            }
            // 아래쪽에 가려져 있던 물품은 바닥에서 짧게 드러난다.
            return new Motion { Item = item, Start = now, FromY = y + (incoming ? Lift : -16f) };
        }

        private static void Place(Image image, float y, float alpha)
        {
            var rect = image.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            image.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
