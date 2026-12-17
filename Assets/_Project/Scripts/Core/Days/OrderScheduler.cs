using System.Collections.Generic;
using System.Linq;

namespace Mosaic.Core
{
    /// <summary>
    /// 그날 주문 일정을 하루 시작 때 미리 정해 두고, 시간이 되면 해당 출고구에 넣는다.
    /// InboundScheduler와 같은 원리(미리 타임라인 → 커서로 진행). 난수는 "orders" 전용 스트림.
    /// </summary>
    public sealed class OrderScheduler : ISimSystem
    {
        // 타임라인 한 줄 = 주문 하나의 생성 예정.
        private struct Entry
        {
            public float Time;          // 주문이 나올 시각(초)
            public string OutboundId;   // 어느 출고구("A"/"B")
            public ItemType ItemType;
            public OrderKind Kind;
            public ItemShape Shape;     // 상품 지정일 때만 의미 있음
            public int Quantity;
            public float TimeLimit;     // 제한 시간(초)
        }

        private readonly SimContext _ctx;
        private readonly List<Entry> _timeline = new List<Entry>();

        // 주문 종류 가중치를 SeededRandom.PickWeighted에 넘기려고 담는 재사용 리스트.
        private readonly List<float> _weights = new List<float>();

        /// <summary>출고구 이름 → 출고구. 하루 시작에 한 번 만든다(주문마다 맵 전체를 훑지 않게).</summary>
        private readonly Dictionary<string, OutboundFacility> _outbounds = new Dictionary<string, OutboundFacility>();

        private int _cursor;
        private int _nextOrderId;

        public OrderScheduler(SimContext ctx)
        {
            _ctx = ctx;
        }

        /// <summary>오늘 아직 안 나온 주문 수. 지금은 쓰는 곳 없음(디버그·UI 확장용).</summary>
        public int Remaining => _timeline.Count - _cursor;

        public void OnDayStart(DayContext day)
        {
            _timeline.Clear();
            _cursor = 0;
            _nextOrderId = 1;
            _outbounds.Clear();
            foreach (var o in _ctx.Grid.OfType<OutboundFacility>()) _outbounds[o.OutboundId] = o;

            var s = day.Settings;
            var rng = day.Stream("orders");
            foreach (var plan in s.Orders)
            {
                _weights.Clear();
                foreach (var w in plan.Mix) _weights.Add(w.Weight);

                for (int i = 0; i < plan.OrderCount; i++)
                {
                    // 주의: 난수 뽑는 순서·횟수를 바꾸면 같은 시드의 모든 날 주문이 달라진다.
                    // Mix가 비어 있으면 물건 목록에 정한 그 물건의 방식(우유 → 임박순 등). 난수는 안 뽑는다.
                    var kind = plan.Mix.Count > 0 ? plan.Mix[rng.PickWeighted(_weights)].Kind : ItemOrderKind(plan.ItemType);
                    var shape = s.Shapes.Count > 0 ? rng.Pick(s.Shapes) : ItemShape.None; // 항상 뽑아서 난수 흐름 유지
                    plan.GetQuantityRange(kind, out int minQty, out int maxQty);   // 종류별 수량(예: 상품 지정 1~2개)
                    _timeline.Add(new Entry
                    {
                        Time = ScheduleTiming.Sample(rng, plan.Distribution, plan.StartFraction, plan.EndFraction,
                            plan.SinePhase, plan.SineAmplitude, s.DurationSeconds),
                        OutboundId = plan.OutboundId,
                        ItemType = plan.ItemType,
                        Kind = kind,
                        Shape = kind == OrderKind.Shape ? shape : ItemShape.None,   // 뽑긴 했어도 상품 지정일 때만 사용
                        Quantity = rng.Range(minQty, maxQty + 1), // int Range는 끝 미포함이라 +1
                        TimeLimit = plan.TimeLimit,
                    });
                }
            }
            // 시각순 정렬(안정 정렬 — InboundScheduler 설명 참고).
            var sorted = _timeline.OrderBy(e => e.Time).ToList();
            _timeline.Clear();
            _timeline.AddRange(sorted);
        }

        /// <summary>물건 목록에 정한 주문 방식. 목록에 없는 종류면 아무거나.</summary>
        private OrderKind ItemOrderKind(ItemType type)
        {
            var spec = _ctx.Settings.Items?.Find(type);
            return spec != null ? spec.OrderKind : OrderKind.Any;
        }

        public void Tick(float now, float dt)
        {
            while (_cursor < _timeline.Count && _timeline[_cursor].Time <= now)
            {
                var e = _timeline[_cursor++];
                var outbound = FindOutbound(e.OutboundId);
                if (outbound == null) continue; // TODO: 맵에 없는 출고구 → 경고 로그
                if (!outbound.IsOpen) continue; // 아직 안 열린 출고구 주문은 Day 데이터 실수 → 감점 없이 버림

                var order = new Order(_nextOrderId++, e.OutboundId, e.ItemType, e.Kind, e.Shape, e.Quantity, now, e.TimeLimit);

                // 대기 주문이 꽉 찼으면 "고객이 돌아감": 목록에 안 넣고 이벤트만(만족도 감점·통계·화면 표시).
                // 일정표는 그대로 두고 여기서만 거르므로, 배치가 달라도 난수 흐름(재현성)은 안 바뀐다.
                if (outbound.Orders.Count >= _ctx.Settings.MaxPendingOrders)
                {
                    _ctx.Events.RaiseOrderDropped(outbound, order);
                    continue;
                }

                outbound.EnqueueOrder(order);
            }
        }

        public void OnDayEnd() { }

        private OutboundFacility FindOutbound(string id)
            => id != null && _outbounds.TryGetValue(id, out var o) ? o : null;
    }
}
