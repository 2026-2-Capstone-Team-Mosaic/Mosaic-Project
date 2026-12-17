using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>플레이그라운드 배열 한 개의 입고 및 정렬 시계. 창을 닫아도 같은 상태로 진행한다.</summary>
    public sealed class ArrayPlayback
    {
        public const float ArrivalSeconds = .54f;
        private readonly Item[] _slots;
        private readonly float[] _arrival;
        private IEnumerator<ArraySortProgram.Step> _steps;
        private ArraySortProgram _pending;
        private float _elapsed;
        public bool Complete { get; private set; }
        public bool Busy => Arriving || _steps != null;
        public bool Arriving { get; private set; }
        public ArraySortProgram.Step? Current => _steps?.Current;
        public float Progress => _steps == null ? 0 : _elapsed / _steps.Current.Duration;
        public float Arrival(int index) => 1f - _arrival[index] / ArrivalSeconds;

        internal ArrayPlayback(Item[] slots)
        {
            _slots = slots;
            _arrival = new float[slots.Length];
        }

        internal void Receive(int slot)
        {
            _arrival[slot] = ArrivalSeconds;
            Arriving = true;
            Complete = false;
        }

        internal void Remove(int slot)
        {
            _arrival[slot] = 0;
            Arriving = Array.Exists(_arrival, remaining => remaining > 0f);
            Schedule(null);
        }

        internal void Schedule(ArraySortProgram program)
        {
            _steps?.Dispose();
            _steps = null;
            _elapsed = 0;
            Complete = false;
            _pending = program;
            if (!Arriving) Begin();
        }

        private void Begin()
        {
            if (_pending == null) return;
            var values = new int[_slots.Length];
            for (int i = 0; i < values.Length; i++) values[i] = _slots[i].Number;
            _steps = _pending.Run(values).GetEnumerator();
            _pending = null;
            NextStep();
        }

        private void NextStep()
        {
            if (_steps.MoveNext()) return;
            _steps.Dispose();
            _steps = null;
            Complete = true;
        }

        public void Advance(float seconds)
        {
            if (seconds <= 0 || !Busy) return;
            if (Arriving)
            {
                float last = 0;
                for (int i = 0; i < _arrival.Length; i++)
                {
                    last = Math.Max(last, _arrival[i]);
                    _arrival[i] = Math.Max(0, _arrival[i] - seconds);
                }
                if (last > seconds) return;
                Arriving = false;
                seconds -= last;
                Begin();
            }
            _elapsed += seconds;
            while (_steps != null && _elapsed >= _steps.Current.Duration)
            {
                var step = _steps.Current;
                _elapsed -= step.Duration;
                step.Apply(_slots);
                NextStep();
            }
        }
    }
}
