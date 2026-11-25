using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 순서 위반 기록: "A5를 꺼냈는데 A2를 꺼냈어야 했다, 이유는 …".
    /// 출고구가 LastViolation으로 들고 있다가, 클릭하면 인스펙터에 보여 준다.
    /// </summary>
    public sealed class OrderViolation
    {
        /// <summary>실제로 꺼낸 물건.</summary>
        public Item Picked;
        /// <summary>꺼냈어야 할 물건.</summary>
        public Item Expected;
        /// <summary>정답 물건이 있던 창고. 화면에서 그 창고를 강조할 때 쓴다.</summary>
        public IItemContainer ExpectedSource;
        public OrderKind Kind;
        /// <summary>사람이 읽을 설명(IOrderRule.ExplainViolation).</summary>
        public string Reason;
    }

    /// <summary>
    /// 심판. 출고구(꺼내기 정책)는 맨 앞만 보고 꺼낼 수 있지만, 심판은 출고구 옆 창고 "전체"를 보고 채점한다.
    /// 이 차이가 게임의 교육 포인트: 큐에 임박순 주문을 넣으면 꺼내기는 되지만 심판에게 걸린다.
    /// </summary>
    /// <remarks>
    /// 출고 로직과 분리한 이유: 채점 기준(예: 임박순은 1초 차이까지는 봐주기)이 바뀌어도 출고 쪽을 안 건드리게.
    /// 반드시 꺼내기 "전" 상태로 호출해야 한다(꺼낸 물건도 후보에 포함되어야 정확히 비교되므로).
    /// 상태가 없어서 하나만 만들어 공유한다(SimContext.Judge).
    /// </remarks>
    public sealed class OrderJudge
    {
        /// <summary>위반이면 OrderViolation, 아니면 null.</summary>
        public OrderViolation Evaluate(Item picked, Order order, IOrderRule rule, IReadOnlyList<IItemContainer> containers)
        {
            // 순서 없는 주문(아무거나·상품 지정)은 위반이 있을 수 없다.
            if (picked == null || !rule.HasPriority) return null;

            // 옆 창고 전체에서 규칙상 가장 앞선 물건(정답) 찾기.
            Item best = null;
            IItemContainer bestSource = null;
            foreach (var container in containers)
            {
                foreach (var item in container.Items)
                {
                    if (item == null || !rule.Accepts(item, order)) continue;
                    if (best != null && rule.Compare(item, best) >= 0) continue;
                    best = item;
                    bestSource = container;
                }
            }

            // 정답을 꺼냈거나, 꺼낸 것이 정답과 동급이면 통과.
            if (best == null || best == picked || rule.Compare(best, picked) >= 0) return null;

            return new OrderViolation
            {
                Picked = picked,
                Expected = best,
                ExpectedSource = bestSource,
                Kind = rule.Kind,
                Reason = rule.ExplainViolation(picked, best),
            };
        }
    }
}
