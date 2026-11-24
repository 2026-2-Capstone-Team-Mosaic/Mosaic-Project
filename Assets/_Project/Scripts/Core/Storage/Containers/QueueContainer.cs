using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 큐: 먼저 들어온 게 맨 앞. 맨 앞만 내놓는다(FIFO). 확인 O(1).
    /// 짝이 되는 주문: 선입선출(Fifo). 다른 순서 주문이 오면 맨 앞이 정답이 아니어도 맨 앞을 내놓는다 → 위반 감점.
    /// </summary>
    /// <remarks>
    /// System.Collections.Generic.Queue가 아니라 List인 이유: 유통기한 폐기 때 중간 물건을 빼야 하는데
    /// Queue는 중간 삭제가 안 된다. 실제 성능은 n ≤ 30이라 상관없다(ItemContainerBase 참고).
    /// </remarks>
    public sealed class QueueContainer : ItemContainerBase
    {
        private readonly List<Item> _items = new List<Item>(); // [0] = 맨 앞(가장 먼저 들어온 것)

        public QueueContainer(int capacity) : base(capacity) { }

        public override string TypeKey => "queue";
        public override int Count => _items.Count;
        public override bool ExposesFrontOnly => true;
        public override IEnumerable<Item> Items => _items;
        public override IReadOnlyList<Item> GetDisplayOrder() => _items;   // 앞에서부터 = 나갈 순서

        protected override void Insert(Item item) => _items.Add(item);       // 뒤에 줄 서기
        protected override bool Remove(Item item) => _items.Remove(item);    // 어디 있든 빼기
        protected override Item PeekFront() => _items.Count > 0 ? _items[0] : null;
    }
}
