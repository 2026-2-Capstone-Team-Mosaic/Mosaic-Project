using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 현재 기획(설계정리 2장 "맨 앞만 보기")의 꺼내기 정책.
    /// - 창고마다 후보를 하나씩 "차례로" 받는다. 확인 시간은 합산.
    /// - 맨 앞만 보는 창고 먼저, 뒤지는 창고 나중.
    /// - 순서 기준이 있는 주문: 후보들 중 규칙상 가장 앞선 것을 꺼냄.
    /// - 순서 기준이 없는 주문(아무거나·상품 지정): 가장 빨리 찾는 창고 한 곳에서 꺼냄.
    /// </summary>
    /// <remarks>
    /// 예) 선입선출 주문, 옆에 큐 창고 + 기본 창고(10개):
    ///   큐: 맨 앞 확인 0.1초, 후보 A3 / 기본: 10개 뒤짐 2.8초, 후보 A1(더 먼저 들어옴)
    ///   → A1을 꺼냄. 시간 = 0.1 + 2.8 + 꺼내기 0.6 = 3.5초.
    ///   (숫자는 BalanceSettings 기본값 기준. 바꾸면 달라짐)
    ///
    /// TODO(팀 확인): 웹 프로토타입 v2 코드와 시간 계산이 정확히 같은지 대조할 것.
    ///   특히 "아무거나"일 때 앞서 확인한 창고들의 확인 시간도 더하는지.
    /// </remarks>
    public sealed class SequentialPickPolicy : IPickPolicy
    {
        // 확인 순서대로 정렬한 창고 목록. 재사용.
        private readonly List<IItemContainer> _ordered = new List<IItemContainer>();

        public PickResult Decide(Order order, IOrderRule rule, IReadOnlyList<IItemContainer> containers, PickCostModel cost)
        {
            var result = new PickResult();

            // 1) 확인 순서 정하기: 맨 앞만 보는 창고(빠름) → 뒤지는 창고(느림)
            _ordered.Clear();
            foreach (var c in containers) if (c.ExposesFrontOnly) _ordered.Add(c);
            foreach (var c in containers) if (!c.ExposesFrontOnly) _ordered.Add(c);

            bool hasBest = false;
            ContainerProposal best = default;
            float searchTotal = 0f;   // 모든 창고 확인 시간 합
            float scanTotal = 0f;     // 그중 "뒤지기"로 쓴 시간 합

            // 2) 창고마다 제안 받고, 가장 좋은 후보 고르기
            foreach (var container in _ordered)
            {
                var p = container.Propose(rule, order, cost);
                result.Considered.Add(p);
                searchTotal += p.SearchSeconds;
                if (p.Method == PickMethod.Scan) scanTotal += p.SearchSeconds;

                if (!p.HasCandidate) continue;

                // "더 좋다"의 기준: 순서 있는 주문이면 규칙상 더 앞선 물건, 없으면 더 빨리 끝나는 창고.
                bool better = !hasBest
                    || (rule.HasPriority
                        ? rule.Compare(p.Candidate, best.Candidate) < 0
                        : p.TotalSeconds < best.TotalSeconds);
                if (better)
                {
                    best = p;
                    hasBest = true;
                }
            }

            if (!hasBest) return result; // 꺼낼 게 없음 → 주문은 계속 대기

            // 3) 결과와 시간 정리
            result.Item = best.Candidate;
            result.Source = best.Container;
            result.Method = best.Method;
            if (rule.HasPriority)
            {
                // 순서 있는 주문: 비교하려고 전부 확인했으니 확인 시간 전부 + 고른 곳 꺼내기 시간
                result.Seconds = searchTotal + best.TakeSeconds;
                result.ScanSeconds = scanTotal;
            }
            else
            {
                // 순서 없는 주문: 고른 창고 한 곳의 시간만 (다른 창고 확인 시간은 안 더함 — 위 TODO 참고)
                result.Seconds = best.TotalSeconds;
                result.ScanSeconds = best.Method == PickMethod.Scan ? best.SearchSeconds : 0f;
            }
            return result;
        }
    }
}
