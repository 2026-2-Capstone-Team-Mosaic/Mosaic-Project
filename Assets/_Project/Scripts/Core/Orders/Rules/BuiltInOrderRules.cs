namespace Mosaic.Core
{
    // 기본 주문 규칙 5종. 하나하나가 작아서 한 파일에 모았다.
    // 새 규칙은 이 파일에 추가하지 말고 새 파일로 만드는 걸 권장(파일 단위로 리뷰·충돌 관리가 쉬움).
    // 새 규칙을 만들면 OrderRuleRegistry.CreateDefault()에 Register도 잊지 말 것.

    /// <summary>＊ 아무거나: 종류만 맞으면 됨. 순서 없음 → 위반 판정도 없음.</summary>
    public sealed class AnyRule : OrderRuleBase
    {
        public override OrderKind Kind => OrderKind.Any;
        public override bool HasPriority => false;
    }

    /// <summary>선 선입선출: 가장 먼저 들어온 것(BornAt이 가장 작은 것). 큐와 짝.</summary>
    public sealed class FifoRule : OrderRuleBase
    {
        public override OrderKind Kind => OrderKind.Fifo;

        public override int Compare(Item a, Item b)
        {
            int c = a.BornAt.CompareTo(b.BornAt);   // 일찍 들어온 쪽이 음수 → 먼저
            return c != 0 ? c : TieBreak(a, b);
        }

        public override string ExplainViolation(Item picked, Item expected)
            => $"{expected.UnitLabel}이(가) {picked.UnitLabel}보다 먼저 들어왔어. (선입선출)";
    }

    /// <summary>임 유통기한 임박순: 상하는 시각(Deadline)이 가장 이른 것. 힙과 짝.</summary>
    public sealed class ExpiryRule : OrderRuleBase
    {
        public override OrderKind Kind => OrderKind.Expiry;

        public override int Compare(Item a, Item b)
        {
            int c = a.Deadline.CompareTo(b.Deadline);   // 1순위: 먼저 상하는 것
            if (c != 0) return c;
            c = a.BornAt.CompareTo(b.BornAt);           // 2순위: 같이 상하면 먼저 들어온 것
            return c != 0 ? c : TieBreak(a, b);         // 3순위: Id
        }

        public override string ExplainViolation(Item picked, Item expected)
            => $"{expected.UnitLabel}이(가) {picked.UnitLabel}보다 먼저 상해. (임박순)";
    }

    /// <summary>최 최신 입고 우선: 가장 나중에 들어온 것(BornAt이 가장 큰 것). 스택과 짝.</summary>
    public sealed class LifoRule : OrderRuleBase
    {
        public override OrderKind Kind => OrderKind.Lifo;

        public override int Compare(Item a, Item b)
        {
            // a, b를 뒤집어 비교 → 늦게 들어온 쪽이 음수(먼저). 동점 처리도 뒤집어서 Id 큰 쪽이 먼저.
            int c = b.BornAt.CompareTo(a.BornAt);
            return c != 0 ? c : TieBreak(b, a);
        }

        public override string ExplainViolation(Item picked, Item expected)
            => $"{expected.UnitLabel}이(가) {picked.UnitLabel}보다 나중에 들어왔어. (최신 입고)";
    }

    /// <summary>
    /// ◇ 상품 지정: 특정 모양이어야 함. 해시와 짝.
    /// 맨 앞만 보는 창고도 맞는 모양이 나올 때까지 뒤진다(RequiresExactMatch 예외 규칙).
    /// 순서는 없다(그 모양이면 아무거나) → 위반 판정 없음. 모양이 틀린 건 애초에 안 꺼낸다.
    /// </summary>
    public sealed class ShapeRule : OrderRuleBase
    {
        public override OrderKind Kind => OrderKind.Shape;
        public override bool HasPriority => false;
        public override bool RequiresExactMatch => true;

        public override bool Accepts(Item item, Order order)
            => item.Type == order.ItemType && item.Shape == order.RequiredShape;
    }
}
