using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 기본 창고: 순서 없는 선반. 빈 칸 아무 데나 넣고, 꺼낼 땐 하나씩 뒤진다. O(n).
    /// 게임적 의미: "아무 주문이나 다 받아 주지만 느린 창고". 자료구조를 쓰는 이유를 체감시키는 비교 대상.
    /// </summary>
    /// <remarks>
    /// TODO: 웹 프로토타입이 "랜덤 빈 칸"이었다면 SeededRandom을 주입해서 같은 동작으로 맞출 것.
    ///       지금은 "첫 번째 빈 칸"이라 꺼내고 넣기를 반복하면 자연스럽게 순서가 섞인다.
    /// List가 아니라 고정 배열(_slots)인 이유: 화면에 선반 칸 위치를 그대로 보여 주려고(빈 칸 = null).
    /// </remarks>
    public sealed class BasicContainer : ItemContainerBase
    {
        // 선반 칸. 길이 = Capacity. 빈 칸은 null.
        private readonly Item[] _slots;
        // 차 있는 칸 수. 매번 배열을 세지 않으려고 따로 들고 있다.
        private int _count;

        public BasicContainer(int capacity) : base(capacity)
        {
            _slots = new Item[Capacity];
        }

        public override string TypeKey => "basic";
        public override int Count => _count;
        public override bool ExposesFrontOnly => false;   // 맨 앞 개념 없음 → 항상 뒤짐

        // null(빈 칸)은 빼고 돌려준다.
        public override IEnumerable<Item> Items
        {
            get
            {
                foreach (var item in _slots)
                    if (item != null) yield return item;
            }
        }

        /// <summary>선반 칸 그대로. 빈 칸은 null.</summary>
        public override IReadOnlyList<Item> GetDisplayOrder() => _slots;

        // 앞에서부터 첫 빈 칸에 넣는다.
        protected override void Insert(Item item)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null) continue;
                _slots[i] = item;
                _count++;
                return;
            }
        }

        // 그 물건이 있는 칸을 비운다(다른 물건은 안 움직임 → 구멍이 생김).
        protected override bool Remove(Item item)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != item) continue;
                _slots[i] = null;
                _count--;
                return true;
            }
            return false;
        }
    }
}
