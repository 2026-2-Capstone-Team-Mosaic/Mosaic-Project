using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>위쪽 여섯 칸은 애니메이션, 수량과 목록은 스택 전체를 기준으로 한다.</summary>
    public sealed class StackInspectorView : StorageInspectorView
    {
        protected override string PanelTitle => "스택 창고";
        protected override string FirstLabel => "최상단 물품";
        protected override string FirstTag => "TOP";
        protected override string InOperation => "PUSH";
        protected override string OutOperation => "POP";
        protected override string OverflowText(int count) => $"아래에 {count - slots.Length}개 더 있음";
        protected override Vector2 MarkerPosition(int visible)
            => new Vector2(275f, slots[visible - 1].rectTransform.anchoredPosition.y + 22f);

        protected override Vector2 ExitOffset => Vector2.up * 32f;
        protected override int ExitIndex => slots[slots.Length - 1].transform.GetSiblingIndex() + 1;
        protected override int ItemIndex(int slot, int count) => Mathf.Min(slots.Length, count) - 1 - slot;
        protected override Vector2 Arrival(Vector2 target, bool incoming)
            => target + (incoming ? ExitOffset : Vector2.down * 8f);
    }
}
