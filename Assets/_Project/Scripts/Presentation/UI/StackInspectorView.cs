using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>스택 상단의 물품을 아래부터 쌓고 가장 위에서 꺼낸다.</summary>
    public sealed class StackInspectorView : StorageInspectorView
    {
        protected override float Duration => 0.28f;
        protected override Vector2 ExitOffset => Vector2.up * 64f;
        protected override int ExitIndex => slots[slots.Length - 1].transform.GetSiblingIndex() + 1;

        protected override int ItemIndex(int slot, int count) => Mathf.Min(slots.Length, count) - 1 - slot;

        protected override Vector2 Arrival(Vector2 target, bool incoming)
            => target + (incoming ? ExitOffset : Vector2.down * 16f);
    }
}
