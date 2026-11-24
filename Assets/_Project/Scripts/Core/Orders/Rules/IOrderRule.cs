namespace Mosaic.Core
{
    /// <summary>
    /// 주문 종류 하나의 "규칙": 어떤 물건이 맞는지, 여러 개면 무엇이 먼저인지, 틀리면 뭐라고 설명할지.
    /// </summary>
    /// <remarks>
    /// 전략 패턴: 출고구·창고·심판은 주문 종류를 switch 하지 않고 이 인터페이스만 본다.
    ///  → 주문 종류가 늘어도(예: 무게순, 가격순) 출고/채점 코드를 안 고친다.
    /// 구현: BuiltInOrderRules.cs (Any, Fifo, Expiry, Lifo, Shape). 조회는 OrderRuleRegistry.
    /// 규칙 객체는 상태(필드)가 없다 → 하나만 만들어 모든 주문이 공유해도 안전.
    /// </remarks>
    public interface IOrderRule
    {
        /// <summary>어떤 주문 종류의 규칙인지.</summary>
        OrderKind Kind { get; }

        /// <summary>이 물건이 주문에 "맞는 물건"인가 (종류, 모양 등). 순서와는 무관.</summary>
        bool Accepts(Item item, Order order);

        /// <summary>순서 기준이 있는가. 선입·임박·최신 = true, 아무거나·상품 지정 = false.</summary>
        bool HasPriority { get; }

        /// <summary>
        /// 맨 앞만 내놓는 창고(큐·스택·힙)도 맞는 게 나올 때까지 뒤져야 하는가.
        /// 상품 지정이 이 예외에 해당한다(모양이 다르면 오배송이라서).
        /// </summary>
        bool RequiresExactMatch { get; }

        /// <summary>
        /// a가 b보다 먼저 나가야 하면 음수, 나중이면 양수, 같으면 0. (List.Sort 비교 함수와 같은 약속)
        /// HasPriority = false면 항상 0.
        /// </summary>
        int Compare(Item a, Item b);

        /// <summary>순서 위반 이유 설명. 출고구 클릭 시 인스펙터에 표시.</summary>
        /// <param name="picked">실제로 꺼낸 물건.</param>
        /// <param name="expected">꺼냈어야 할 물건.</param>
        string ExplainViolation(Item picked, Item expected);
    }
}
