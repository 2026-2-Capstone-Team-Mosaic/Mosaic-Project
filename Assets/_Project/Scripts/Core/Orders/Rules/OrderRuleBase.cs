namespace Mosaic.Core
{
    /// <summary>
    /// 규칙들의 공통 기본값. 기본은 "종류만 맞으면 맞는 물건, 순서 기준 있음".
    /// 자식은 Kind만 필수로 정하고, 다른 건 필요한 것만 override.
    /// </summary>
    /// <remarks>
    /// IOrderRule(약속) + OrderRuleBase(기본 구현) 짝. 지금은 모든 규칙이 이걸 상속해서
    /// 인터페이스 쪽은 없어도 동작은 같다(단순화 후보).
    /// </remarks>
    public abstract class OrderRuleBase : IOrderRule
    {
        public abstract OrderKind Kind { get; }
        public virtual bool HasPriority => true;
        public virtual bool RequiresExactMatch => false;

        /// <summary>기본: 물건 종류(A/B)만 맞으면 OK.</summary>
        public virtual bool Accepts(Item item, Order order) => item.Type == order.ItemType;

        /// <summary>기본: 순서 없음(0). 순서 있는 규칙은 반드시 override.</summary>
        public virtual int Compare(Item a, Item b) => 0;

        public virtual string ExplainViolation(Item picked, Item expected)
            => $"{expected.UnitLabel}이(가) {picked.UnitLabel}보다 먼저 나갔어야 했어.";

        /// <summary>
        /// 동점일 때 Id로 순서를 고정한다. 이게 없으면 같은 시각에 들어온 두 물건 중 무엇이 정답인지가
        /// 탐색 순서에 따라 달라져서, 같은 플레이인데 위반 판정이 바뀔 수 있다.
        /// </summary>
        protected static int TieBreak(Item a, Item b) => a.Id.CompareTo(b.Id);
    }
}
