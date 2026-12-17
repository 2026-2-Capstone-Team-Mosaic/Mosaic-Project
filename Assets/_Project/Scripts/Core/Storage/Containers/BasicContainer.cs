using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>배열 창고. 기본은 첫 빈칸에 저장하고, 정렬을 설정한 배열은 모든 칸이 차야 정렬한다.</summary>
    public sealed class BasicContainer : ItemContainerBase
    {
        // 선반 칸. 길이 = Capacity. 빈 칸은 null.
        private readonly Item[] _slots;
        // 차 있는 칸 수. 매번 배열을 세지 않으려고 따로 들고 있다.
        private int _count;

        public ArrayPlayback Playback { get; }
        public ArraySortProgram Crafted { get; private set; }

        public BasicContainer(int capacity, bool animate = false) : base(capacity)
        {
            _slots = new Item[Capacity];
            if (animate) Playback = new ArrayPlayback(_slots);
        }

        public static BasicContainer CreatePlayground()
        {
            var array = new BasicContainer(ArraySortProgram.Width, animate: true);
            array.SetProgram(ArraySortProgram.Preset(ArraySortProgram.Algorithm.Bubble));
            return array;
        }

        public override string TypeKey => "basic";
        public override int Count => _count;
        public override bool ExposesFrontOnly => false;   // 맨 앞 개념 없음 → 항상 뒤짐

        public ArraySortProgram Program { get; private set; }

        public void SetProgram(ArraySortProgram program)
        {
            if (program?.Method == ArraySortProgram.Algorithm.Crafted) Crafted = program;
            Program = program;
            ScheduleSort();
        }

        private void ScheduleSort()
        {
            if (!IsFull) return;
            if (Playback != null)
            {
                Playback.Schedule(Program);
                return;
            }
            if (Program == null) return;
            var numbers = new int[Count];
            for (int i = 0; i < Count; i++) numbers[i] = _slots[i].Number;
            foreach (var step in Program.Run(numbers)) step.Apply(_slots);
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
                Playback?.Receive(i);
                ScheduleSort();
                return;
            }
        }

        // 그 물건이 있는 칸을 비운다(다른 물건은 안 움직임 → 구멍이 생김).
        protected override bool Remove(Item item)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != item) continue;
                Playback?.Remove(i);
                _slots[i] = null;
                _count--;
                return true;
            }
            return false;
        }
    }
}
