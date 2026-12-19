using Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>큐의 앞쪽을 설치 방향으로 두고, 먼저 들어온 물품부터 출구 쪽에 그린다.</summary>
    public sealed class QueueInspectorView : StorageInspectorView
    {
        [SerializeField] private Image frame;
        [SerializeField] private Sprite forwardFrame;
        [SerializeField] private Sprite reverseFrame;
        [SerializeField] private Image gap;
        [SerializeField] private Image front;

        // 914×704 프레임에 그려진 레일의 중심과 등각 투영 간격.
        private static readonly Vector2 Center = new Vector2(0f, -6f);
        private const float Pitch = 92f;
        private Direction? _facing;
        private Vector2 _axis;

        protected override string PanelTitle => "큐 창고";
        protected override string FirstLabel => "다음 출고 물품";
        protected override string FirstTag => "FRONT";
        protected override string InOperation => "ENQUEUE";
        protected override string OutOperation => "DEQUEUE";
        protected override string OverflowText(int count) => $"중간에 {count - (slots.Length - 1)}개 더 있음";

        protected override Vector2 MarkerPosition(int visible)
        {
            // 레일을 좌우 반전해도 글자는 정방향으로 출구 쪽 상자 바깥에 표시한다.
            var rail = (RectTransform)frame.transform.parent;
            var head = rail.anchoredPosition + Vector2.Scale(Anchors[0], rail.localScale);
            return head + new Vector2(190f - 42.5f, _axis.y > 0 ? 76f : -48f);
        }

        protected override Vector2 ExitOffset => _axis * 159f;
        protected override int ExitIndex => _axis.y > 0f ? frame.transform.GetSiblingIndex() + 1
                                                        : front.transform.GetSiblingIndex();

        protected override void Configure(Direction facing)
        {
            if (_facing == facing) return;
            _facing = facing;
            bool mirror = facing == Direction.Right || facing == Direction.Left;
            bool reverse = facing == Direction.Up || facing == Direction.Right;
            var scale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            _axis = new Vector2(scale.x * 0.8660254f, -0.5f) * (reverse ? -1f : 1f);
            frame.sprite = reverse ? reverseFrame : forwardFrame;
            frame.transform.localScale = front.transform.localScale = gap.transform.localScale = scale;

            // 논리적 순서는 유지하고 카메라에 가까운 상자가 나중에 그려지도록 한다.
            for (int i = 0; i < slots.Length; i++)
            {
                int index = reverse ? i : slots.Length - 1 - i;
                slots[index].transform.SetSiblingIndex(i + 1);
                slots[index].transform.localScale = scale;
                Anchors[index] = Center + _axis * (((slots.Length - 1) * 0.5f - index) * Pitch);
            }
            gap.rectTransform.anchoredPosition = Anchors[3] + Vector2.down;
        }

        protected override void UpdateLayout(int count)
        {
            bool abbreviated = count > slots.Length;
            if (gap.gameObject.activeSelf != abbreviated) gap.gameObject.SetActive(abbreviated);
        }

        protected override int ItemIndex(int slot, int count)
        {
            if (count <= slots.Length) return slot < count ? slot : -1;
            // 앞 세 개, 생략 기호, 뒤 두 개.
            if (slot < 3) return slot;
            return slot == 3 ? -1 : count - (slots.Length - slot);
        }

        protected override Vector2 Arrival(Vector2 target, bool incoming)
            => incoming ? Center - _axis * 355f : target - _axis * 55f;
    }
}
