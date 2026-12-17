using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>배열 창고. 기본은 첫 빈칸에 저장하고, 공방에서 설정한 경우에만 입고 후 정렬한다.</summary>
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

        public ArraySortProgram Program { get; private set; }

        public void SetProgram(ArraySortProgram program)
        {
            Program = program;
            SortOccupied();
        }

        private void SortOccupied()
        {
            if (Program == null || Count < 2) return;
            // 빈칸은 고정한다. 품목 번호가 같아도 물품 ID, 유통기한, 로봇이 예약한 참조가 유지된다.
            var positions = new int[Count];
            var numbers = new int[Count];
            int n = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null) continue;
                positions[n] = i;
                numbers[n++] = _slots[i].Number;
            }
            foreach (var step in Program.Run(numbers))
            {
                if (!step.Swap) continue;
                int left = positions[step.Left], right = positions[step.Right];
                (_slots[left], _slots[right]) = (_slots[right], _slots[left]);
            }
        }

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
                SortOccupied();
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
