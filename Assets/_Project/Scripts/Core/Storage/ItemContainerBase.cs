using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 자료구조 창고들의 공통 뼈대 (템플릿 메서드 패턴).
    /// "맨 앞만 보기 vs 하나씩 뒤지기" 규칙은 여기 한 곳에만 있고,
    /// 자식 클래스는 "맨 앞이 뭔지", "넣고 빼는 법", "뒤지는 순서"만 알려 주면 된다.
    /// </summary>
    /// <remarks>
    /// 자식이 꼭 구현할 것(abstract): TypeKey, Count, ExposesFrontOnly, Items, GetDisplayOrder, Insert, Remove
    /// 자식이 필요하면 바꿀 것(virtual): PeekFront, ScanOrder, GetTakeSeconds, Propose
    ///
    /// 참고: 여기 구현의 실제 연산 비용(List.RemoveAt(0) 등)과 게임 속 시간 비용(PickCostModel)은 별개다.
    /// 게임이 가르치는 O(1)/O(n)은 PickCostModel로 "시간"을 매겨서 표현하고,
    /// 실제 코드는 n ≤ 30이라 단순하게 짰다(진짜 링 버퍼 큐 같은 건 필요 없음).
    /// </remarks>
    public abstract class ItemContainerBase : IItemContainer
    {
        /// <summary>RemoveWhere용 임시 목록. 매번 새로 만들지 않고 재사용한다(매 스텝 불리므로 GC 부담 방지).</summary>
        private readonly List<Item> _removeScratch = new List<Item>();

        /// <param name="capacity">최대 칸 수. 0 이하가 들어와도 최소 1로.</param>
        protected ItemContainerBase(int capacity)
        {
            Capacity = Math.Max(1, capacity);
        }

        public abstract string TypeKey { get; }
        public int Capacity { get; }
        public abstract int Count { get; }
        public bool IsFull => Count >= Capacity;
        public abstract bool ExposesFrontOnly { get; }
        public abstract IEnumerable<Item> Items { get; }
        public abstract IReadOnlyList<Item> GetDisplayOrder();

        // 공통 검사(null, 꽉 참)는 여기서 하고, 실제 넣기는 자식의 Insert에 맡긴다.
        public bool TryInsert(Item item)
        {
            if (item == null || IsFull) return false;
            Insert(item);
            return true;
        }

        public bool Take(Item item) => item != null && Remove(item);

        /// <summary>자료구조에 실제로 넣기. 호출 전에 공간이 있는 게 보장된다.</summary>
        protected abstract void Insert(Item item);

        /// <summary>그 물건을 자료구조에서 빼기(위치 상관없이). 없으면 false.</summary>
        protected abstract bool Remove(Item item);

        /// <summary>맨 앞 물건(다음에 나갈 것). 맨 앞 개념이 없는 구조(기본·해시)는 null.</summary>
        protected virtual Item PeekFront() => null;

        /// <summary>하나씩 뒤질 때의 순서. 기본은 Items 순서. 스택은 위에서부터 뒤지도록 바꾼다.</summary>
        protected virtual IEnumerable<Item> ScanOrder() => Items;

        /// <summary>꺼내는 데 드는 시간. 힙은 sift-down 시간을 더하도록 override.</summary>
        protected virtual float GetTakeSeconds(PickCostModel cost) => cost.TakeSeconds;

        /// <summary>
        /// 이 게임의 핵심 규칙이 들어 있는 곳.
        ///  - 맨 앞만 보는 구조(큐·스택·힙): 주문이 뭐든 자기 맨 앞만 확인. 맞으면 내놓고, 안 맞으면 "없음".
        ///    단, 상품 지정(RequiresExactMatch)은 예외로 하나씩 뒤진다(모양이 다르면 오배송이라).
        ///  - 나머지(기본 창고): 하나씩 뒤진다.
        ///  - 충돌 규칙(Day 재설계): 물건 종류가 섞인 창고는 맨 앞만 볼 수 없어서 하나씩 뒤진다.
        ///    해시 분류기 충돌로 다른 물건이 한 창고에 모이면 "막힘"이 아니라 "느림"이 된다.
        /// 해시 창고는 상품 지정일 때 바로 찾아가도록 이 메서드를 통째로 override 한다.
        /// </summary>
        public virtual ContainerProposal Propose(IOrderRule rule, Order order, PickCostModel cost)
        {
            if (ExposesFrontOnly && !rule.RequiresExactMatch && !HoldsMixedTypes())
            {
                var front = PeekFront();
                bool ok = front != null && rule.Accepts(front, order);   // 종류가 맞나
                return new ContainerProposal(this, ok ? front : null, cost.PeekSeconds,
                    ok ? GetTakeSeconds(cost) : 0f, front != null ? 1 : 0, PickMethod.FrontOnly);
            }
            return ProposeByScan(rule, order, cost);
        }

        /// <summary>물건 종류가 2개 이상 섞여 있나. 빈 칸(null)은 건너뛴다.</summary>
        public bool HoldsMixedTypes()
        {
            bool found = false;
            ItemType first = default;
            foreach (var item in Items)
            {
                if (item == null) continue;
                if (!found) { first = item.Type; found = true; }
                else if (item.Type != first) return true;
            }
            return false;
        }

        /// <summary>
        /// 하나씩 뒤지기. 순서 기준이 있는 주문(선입·임박·최신)이면 끝까지 다 보고 가장 앞선 것,
        /// 없는 주문(아무거나·상품 지정)이면 처음 맞는 것에서 멈춘다.
        /// 확인 시간 = 들여다본 개수 × ScanSecondsPerItem → "기본 창고는 느리다"가 여기서 나온다.
        /// </summary>
        protected ContainerProposal ProposeByScan(IOrderRule rule, Order order, PickCostModel cost)
        {
            Item best = null;
            int checkedCount = 0;
            foreach (var item in ScanOrder())
            {
                if (item == null) continue; // 기본 창고의 빈 칸
                checkedCount++;
                if (!rule.Accepts(item, order)) continue;
                if (best == null || rule.Compare(item, best) < 0) best = item;
                if (!rule.HasPriority) break;   // 순서 상관없으면 첫 번째로 맞는 것에서 끝
            }

            return new ContainerProposal(this, best, checkedCount * cost.ScanSecondsPerItem,
                best != null ? GetTakeSeconds(cost) : 0f, checkedCount, PickMethod.Scan);
        }

        public int RemoveWhere(Predicate<Item> match, List<Item> removed)
        {
            // 순회(foreach) 중에는 컬렉션을 바꿀 수 없어서(예외 남) "고르기"와 "빼기"를 두 단계로 나눈다.
            var targets = _removeScratch;
            targets.Clear();
            foreach (var item in Items)
                if (item != null && match(item)) targets.Add(item);
            if (targets.Count == 0) return 0;

            foreach (var item in targets)
            {
                Remove(item);
                removed?.Add(item);
            }
            int count = targets.Count;
            targets.Clear(); // 꺼낸 물건을 계속 붙잡고 있지 않게
            return count;
        }

        // "모든 물건에 true"인 조건으로 RemoveWhere = 전부 빼기.
        public void Clear(List<Item> removed) => RemoveWhere(_ => true, removed);
    }
}
