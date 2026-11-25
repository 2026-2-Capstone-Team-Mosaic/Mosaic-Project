using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 스택: 가장 나중에 들어온 게 맨 위. 맨 위만 내놓는다(LIFO). 확인 O(1).
    /// 짝이 되는 주문: 최신 입고 우선(Lifo).
    /// </summary>
    /// <remarks>
    /// System.Collections.Generic.Stack이 아니라 List인 이유: 중간 물건 삭제(유통기한 폐기)가 필요해서.
    /// 리스트 끝 = 맨 위. (앞을 맨 위로 하면 넣을 때마다 Insert(0)로 전부 밀어야 해서 끝을 위로 씀)
    /// </remarks>
    public sealed class StackContainer : ItemContainerBase
    {
        private readonly List<Item> _items = new List<Item>(); // 마지막 = 맨 위
        private readonly List<Item> _display = new List<Item>();   // 뒤집은 목록 재사용

        public StackContainer(int capacity) : base(capacity) { }

        public override string TypeKey => "stack";
        public override int Count => _items.Count;
        public override bool ExposesFrontOnly => true;
        public override IEnumerable<Item> Items => _items;

        /// <summary>나갈 순서(맨 위부터)로 뒤집어서 돌려준다.</summary>
        public override IReadOnlyList<Item> GetDisplayOrder()
        {
            _display.Clear();
            for (int i = _items.Count - 1; i >= 0; i--) _display.Add(_items[i]);
            return _display;
        }

        protected override void Insert(Item item) => _items.Add(item);      // 맨 위에 쌓기
        protected override bool Remove(Item item) => _items.Remove(item);
        protected override Item PeekFront() => _items.Count > 0 ? _items[_items.Count - 1] : null;

        /// <summary>상품 지정으로 뒤질 때도 위에서부터 뒤진다(현실의 쌓인 상자처럼).</summary>
        protected override IEnumerable<Item> ScanOrder()
        {
            for (int i = _items.Count - 1; i >= 0; i--) yield return _items[i];
        }
    }
}
