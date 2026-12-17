using Mosaic.Core;

namespace Mosaic.Presentation
{
    // 물류가 돌지 않는 자유 배치 모드 전용. 세션의 설비나 이벤트에는 물품을 넣지 않는다.
    public sealed class InspectorPreview
    {
        private const float Interval = ArrayPlayback.ArrivalSeconds * 3;
        private static readonly int[] Deadlines = { 8, 17, 12, 32, 21, 26 };
        private static readonly ItemType[] Types = { ItemType.B, ItemType.A, ItemType.B, ItemType.A, ItemType.A, ItemType.B };
        public IItemContainer Container { get; }
        public float Now { get; private set; }
        private float _next;
        private int _step, _serial;

        public InspectorPreview(IItemContainer source)
        {
            Container = source switch
            {
                HeapContainer _ => new HeapContainer(source.Capacity),
                StackContainer _ => new StackContainer(source.Capacity),
                QueueContainer _ => new QueueContainer(source.Capacity),
                BasicContainer _ => BasicContainer.CreatePlayground(),
                _ => throw new System.ArgumentException(nameof(source))
            };
            Reset();
        }

        private Item Create(float lifetime)
        {
            int i = _serial++;
            return new Item(-1000 + i, Types[i % Types.Length], ItemShape.None, i, Now, lifetime);
        }

        private void Reset()
        {
            Container.Clear(null);
            Now = 0;
            _step = _serial = 0;
            _next = Interval;
            if (Container is BasicContainer) return;
            bool heap = Container is HeapContainer;
            for (int i = 0; i < (heap ? 6 : 5) && !Container.IsFull; i++)
                Container.TryInsert(Create(heap ? Deadlines[i] : 45));
        }

        public Item Advance(float dt)
        {
            if (dt <= 0) return null;
            Now += dt;
            if (Container is BasicContainer array)
            {
                bool wasBusy = array.Playback.Busy;
                array.Playback.Advance(dt);
                if (wasBusy && array.Playback.Complete) _next = Now + Interval;
                if (array.Playback.Busy || Now < _next) return null;
                if (array.IsFull)
                {
                    if (array.Program == null) return null;
                    array.Clear(null);
                }
                _next = Now + Interval;
                var box = Create(float.PositiveInfinity);
                array.TryInsert(box);
                return box;
            }
            if (Now < _next) return null;
            _next += Interval;
            _step++;
            bool heap = Container is HeapContainer;
            if (_step == (heap ? 4 : 9)) { Reset(); return null; }
            if ((heap && _step == 3 || !heap && _step > 4) && Container.Count != 0)
                Container.Take(Container.GetDisplayOrder()[0]);
            else if ((!heap || _step == 1) && !Container.IsFull)
            {
                var item = Create(heap ? 4 : 45);
                Container.TryInsert(item);
                return item;
            }
            return null;
        }
    }
}
