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
        private Image _outgoing;
        private float _exitStart;
        private float _exitY;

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

                _outgoing = Instantiate(slots[0], transform, false);
                _outgoing.name = "Outgoing";
                _outgoing.transform.SetSiblingIndex(slots[slots.Length - 1].transform.GetSiblingIndex() + 1);
            }
            _outgoing.gameObject.SetActive(false);
            Sync(stack, 0f, null, true);
        }

        public void Store(StackContainer stack, Item item, float now) => Sync(stack, now, item, false);

        public void Load(StackContainer stack, Item item, float now)
        {
            // 실제로 꺼낸 물건만 복사한다. 만료로 사라진 물건에는 출고 연출이 없다.
            for (int i = 0; i < slots.Length; i++)
            {
                if (_shown[i].Item != item) continue;
                _exitStart = now;
                _exitY = slots[i].rectTransform.anchoredPosition.y;
                _outgoing.sprite = slots[i].sprite;
                _outgoing.gameObject.SetActive(true);
                break;
            }
            Tick(stack, now);
        }

        public void Tick(StackContainer stack, float now)
        {
            Sync(stack, now, null, false);
            if (!_outgoing.gameObject.activeSelf) return;
            float t = Mathf.Clamp01((now - _exitStart) / Duration);
            if (t >= 1f) _outgoing.gameObject.SetActive(false);
            else Place(_outgoing, _exitY + Lift * t, 1f - t * t);
        }

        private void Sync(StackContainer stack, float now, Item incoming, bool instant)
        {
            // GetDisplayOrder가 같은 목록을 재사용하므로 물건 참조를 칸별로 보관한다.
            var items = stack.GetDisplayOrder();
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
