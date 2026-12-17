using System.Collections.Generic;
using Mosaic.Core;

namespace Mosaic.Presentation
{
    // 컨테이너가 이미 수행한 교환을 물품 참조로 추적한다. 실제 힙은 변경하지 않는다.
    public sealed class HeapPlayback
    {
        public const int Visible = 7;
        public enum Action { Idle, Arrival, Exit, Replace, Up, Down }
        public Action Current { get; private set; }
        public int From { get; private set; }
        public int To { get; private set; }
        public float Progress { get; private set; }
        public IReadOnlyList<Item> Frame => _frame;
        public IReadOnlyList<Item> Ordered => _ordered;

        private readonly List<Item> _target = new(30);
        private readonly List<Item> _frame = new(30);
        private readonly List<Item> _ordered = new(30);
        private float _start;
        private int _destination;

        public void Sync(HeapContainer heap, float now, bool instant = false, Item incoming = null, Item discarded = null)
        {
            var items = heap.GetDisplayOrder();
            bool changed = items.Count != _target.Count;
            for (int i = 0; !changed && i < items.Count; i++) changed = items[i] != _target[i];
            if (instant || changed)
            {
                // 연속 입출고 때는 이전 장면을 끝내고 가장 최근 변화부터 표시한다.
                Settle();
                _target.Clear();
                for (int i = 0; i < items.Count; i++) _target.Add(items[i]);
                _ordered.Clear();
                _ordered.AddRange(_target);
                _ordered.Sort(heap.ComparePriority);
                _start = now;
                if (instant || !BeginChange(incoming, discarded)) Settle();
            }
            while (Current != Action.Idle)
            {
                bool swapping = Current == Action.Up || Current == Action.Down;
                float duration = swapping ? ArraySortProgram.Step.ExchangeSeconds : ArrayPlayback.ArrivalSeconds;
                if (now - _start < duration)
                {
                    Progress = System.Math.Max(0f, (now - _start) / duration);
                    return;
                }
                _start += duration;
                Advance();
            }
        }

        private bool BeginChange(Item incoming, Item discarded)
        {
            int last = _frame.Count - 1;
            if (incoming != null && _target.Count == _frame.Count + 1)
            {
                _destination = _target.IndexOf(incoming);
                if (_destination < 0 || _destination >= Visible) return false;
                _frame.Add(incoming);
                int index = last + 1;
                // 4층 이하는 생략하고 처음 보이는 노드에서부터 보여 준다.
                while (index >= Visible)
                {
                    int parent = (index - 1) / 2;
                    Swap(index, parent);
                    index = parent;
                }
                Start(Action.Arrival, -1, index);
                return true;
            }
            if (last != _target.Count || _frame[0] == discarded || _target.Contains(_frame[0])) return false;
            _destination = last == 0 ? -1 : _target.IndexOf(_frame[last]);
            if (last > 0 && _destination < 0) return false;
            Start(Action.Exit, 0, -1);
            return true;
        }

        private void Advance()
        {
            switch (Current)
            {
                case Action.Exit:
                    int last = _frame.Count - 1;
                    if (last == 0) { Settle(); return; }
                    _frame[0] = _frame[last];
                    _frame.RemoveAt(last);
                    Start(Action.Replace, last, 0);
                    return;
                case Action.Up:
                case Action.Down:
                    Swap(From, To);
                    break;
            }
            if (To == _destination) { Settle(); return; }
            if (Current == Action.Arrival || Current == Action.Up)
            {
                if (To == 0) { Settle(); return; }
                Start(Action.Up, To, (To - 1) / 2);
                return;
            }
            int child = _destination;
            while (child > 0 && (child - 1) / 2 != To) child = (child - 1) / 2;
            if (child <= 0 || child >= Visible) { Settle(); return; }
            Start(Action.Down, To, child);
        }

        private void Swap(int a, int b) => (_frame[a], _frame[b]) = (_frame[b], _frame[a]);

        private void Start(Action action, int from, int to)
        {
            Current = action;
            From = from;
            To = to;
            Progress = 0;
        }

        private void Settle()
        {
            _frame.Clear();
            _frame.AddRange(_target);
            Start(Action.Idle, -1, -1);
        }
    }
}
