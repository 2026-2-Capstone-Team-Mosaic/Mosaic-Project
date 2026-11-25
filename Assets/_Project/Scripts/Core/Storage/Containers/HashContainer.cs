using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 해시 창고: 모양별 칸(버킷). 상품 지정 주문이면 해당 모양 칸으로 바로 간다(O(1)).
    /// 그 밖의 주문은 순서 정보가 없어서 하나씩 뒤진다(O(n)).
    /// 게임적 의미: "키로 바로 찾기"의 장점과 "순서는 모른다"는 단점을 동시에 보여 준다.
    /// </summary>
    public sealed class HashContainer : ItemContainerBase
    {
        // 모양 → 그 모양 물건들. 처음 들어오는 모양이면 리스트를 새로 만든다.
        private readonly Dictionary<ItemShape, List<Item>> _buckets = new Dictionary<ItemShape, List<Item>>();

        // GetDisplayOrder 결과를 담는 재사용 리스트.
        private readonly List<Item> _display = new List<Item>();
        private int _count;

        public HashContainer(int capacity) : base(capacity) { }

        public override string TypeKey => "hash";
        public override int Count => _count;
        public override bool ExposesFrontOnly => false;

        // 버킷들을 차례로 펼쳐서 돌려준다. (Dictionary 순서라 "의미 있는 순서"는 아님)
        public override IEnumerable<Item> Items
        {
            get
            {
                foreach (var bucket in _buckets.Values)
                    foreach (var item in bucket) yield return item;
            }
        }

        /// <summary>그 모양 칸의 물건들. 없으면 빈 목록(null 아님 → 쓰는 쪽이 null 체크 안 해도 됨).</summary>
        public IReadOnlyList<Item> GetBucket(ItemShape shape)
            => _buckets.TryGetValue(shape, out var list) ? list : (IReadOnlyList<Item>)System.Array.Empty<Item>();

        public override IReadOnlyList<Item> GetDisplayOrder()
        {
            _display.Clear();
            _display.AddRange(Items);
            return _display;
        }

        /// <summary>상품 지정이면 버킷 직행(확인 1번, HashLookupSeconds), 아니면 부모의 "하나씩 뒤지기".</summary>
        public override ContainerProposal Propose(IOrderRule rule, Order order, PickCostModel cost)
        {
            if (rule.RequiresExactMatch && order.RequiredShape != ItemShape.None)
            {
                Item found = null;
                foreach (var item in GetBucket(order.RequiredShape))
                {
                    if (!rule.Accepts(item, order)) continue;   // 모양은 같아도 종류(A/B)가 다를 수 있음
                    found = item;
                    break;
                }
                return new ContainerProposal(this, found, cost.HashLookupSeconds,
                    found != null ? cost.TakeSeconds : 0f, 1, PickMethod.DirectLookup);
            }
            return ProposeByScan(rule, order, cost);
        }

        protected override void Insert(Item item)
        {
            if (!_buckets.TryGetValue(item.Shape, out var list))
            {
                list = new List<Item>();
                _buckets[item.Shape] = list;
            }
            list.Add(item);
            _count++;
        }

        protected override bool Remove(Item item)
        {
            if (!_buckets.TryGetValue(item.Shape, out var list) || !list.Remove(item)) return false;
            _count--;
            return true;
        }
    }
}
