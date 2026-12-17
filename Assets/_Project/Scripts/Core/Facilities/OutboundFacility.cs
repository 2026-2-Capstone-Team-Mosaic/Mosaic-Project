using System.Collections.Generic;

namespace Mosaic.Core
{
    // 출고구는 주문과 인수 상태를 관리하고, 하차가 끝나면 실적을 반영한다.
    public sealed class OutboundFacility : Facility
    {
        private readonly List<Order> _orders = new List<Order>();
        private Order _assigned;

        public OutboundFacility(FacilitySpec spec) : base(spec) { }

        public string OutboundId => Tag;
        public IReadOnlyList<Order> Orders => _orders;
        public bool IsBusy => _assigned != null;

        /// <summary>열리는 Day. 맵 데이터(MapLayout.Fixed.OpenDay)에서 온다. 1 = 처음부터.</summary>
        public int OpenDay => Ctx != null && OutboundId != null && Ctx.OutboundOpenDays.TryGetValue(OutboundId, out int d) ? d : 1;

        /// <summary>오늘 열려 있나. 닫힌 출고구는 주문을 받지 않고 로봇도 그 옆에 서지 않는다. Day가 없으면(플레이그라운드) 열림.</summary>
        public bool IsOpen => Ctx?.Day == null || Ctx.Day.Number >= OpenDay;
        public OrderViolation LastViolation { get; private set; }

        public void EnqueueOrder(Order order)
        {
            _orders.Add(order);
            Ctx.Events.RaiseOrderCreated(order);
        }

        public override void Tick(float dt)
        {
            for (int i = _orders.Count - 1; i >= 0; i--)
            {
                var order = _orders[i];
                if (order == _assigned || !order.IsTimedOut(Ctx.Now)) continue;
                _orders.RemoveAt(i);
                Ctx.Events.RaiseOrderFailed(this, order);
            }
        }

        internal void Assign(Order order) => _assigned = order;
        internal void Release()
        {
            var order = _assigned;
            _assigned = null;
            if (order != null && order.IsTimedOut(Ctx.Now) && _orders.Remove(order))
                Ctx.Events.RaiseOrderFailed(this, order);
        }

        internal void Receive(PickResult result, OrderViolation violation)
        {
            var order = _assigned;
            bool late = order.IsTimedOut(Ctx.Now);
            order.MarkOneFulfilled();
            order.DeliveredLate = late && order.IsComplete;
            _assigned = null;
            Ctx.Events.RaiseItemPicked(this, order, result);
            if (violation != null)
            {
                LastViolation = violation;
                Ctx.Events.RaiseOrderViolated(this, order, violation);
            }
            if (order.IsComplete)
            {
                _orders.Remove(order);
                if (order.DeliveredLate) Ctx.Events.RaiseOrderDeliveredLate(this, order);
                Ctx.Events.RaiseOrderCompleted(this, order);
            }
            else if (late)
            {
                _orders.Remove(order);
                Ctx.Events.RaiseOrderFailed(this, order);
            }
        }

        public override void OnDayStart()
        {
            _orders.Clear();
            Release();
            LastViolation = null;
        }

        public override void OnDayEnd(List<Item> leftovers)
        {
            Release();
            _orders.Clear();
        }
    }
}
