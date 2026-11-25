using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 출고구(맵 고정). 주문이 있을 때만, 바로 옆(앞쪽 제외 세 방향)에 붙은 창고에서 물건을 꺼낸다.
    /// 하나 꺼낼 때마다 "꺼내는 시간"(자료구조마다 다름) 동안 바쁘다.
    /// </summary>
    /// <remarks>
    /// 출고구는 "주문 목록 관리 + 바쁜 시간 처리"만 한다(단일 책임).
    ///  - 어느 창고에서 무엇을 꺼낼지, 몇 초 걸릴지 → IPickPolicy (SequentialPickPolicy)
    ///  - 주문 규칙을 어겼는지 채점 → OrderJudge
    ///  - 규칙 자체(선입선출이면 무엇이 정답인가) → IOrderRule
    /// 이렇게 나눠서, 꺼내기 방식을 바꾸고 싶으면 정책만 갈아 끼우면 된다.
    ///
    /// 한 스텝 흐름:
    ///  마감 지난 주문 실패 처리 → (꺼내는 중이면) 남은 시간 줄이고 다 되면 완료 처리
    ///                          → (한가하면) 새로 꺼내기 시작
    /// </remarks>
    public sealed class OutboundFacility : Facility
    {
        // 지금 꺼내는 중인 작업 하나. 꺼내기 "시작" 때 물건을 창고에서 빼 두고, 시간이 다 되면 주문에 반영한다.
        private sealed class PendingPick
        {
            public Order Order;
            public PickResult Result;
            public OrderViolation Violation;   // 위반 없으면 null
            public float SecondsLeft;
        }

        // 이 출고구의 주문 목록. 오래된 것이 앞.
        private readonly List<Order> _orders = new List<Order>();

        // 이웃 창고 목록을 담는 재사용 리스트(매 스텝 new 방지).
        private readonly List<IItemContainer> _adjacent = new List<IItemContainer>();

        private PendingPick _pending;

        public OutboundFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>출고구 이름("A"/"B"). 맵 데이터의 Tag를 그대로 쓴다.</summary>
        public string OutboundId => Tag;

        /// <summary>대기 중인 주문(읽기용). 주문 레일 UI가 쓴다.</summary>
        public IReadOnlyList<Order> Orders => _orders;

        /// <summary>꺼내는 중인가.</summary>
        public bool IsBusy => _pending != null;

        /// <summary>지금 꺼내기 남은 시간(초). 화면의 진행 바용.</summary>
        public float BusySecondsLeft => _pending?.SecondsLeft ?? 0f;

        /// <summary>마지막 순서 위반 (출고구를 클릭하면 인스펙터에 이유 표시).</summary>
        public OrderViolation LastViolation { get; private set; }

        /// <summary>새 주문 받기. OrderScheduler가 부른다.</summary>
        public void EnqueueOrder(Order order) => _orders.Add(order);

        /// <summary>
        /// 꺼낼 수 있는 이웃 창고들. 출고구가 바라보는 쪽(주문 레일 쪽)은 제외.
        /// 매 스텝 다시 모으는 이유: 정비 때 창고를 옮길 수 있어서. 운영 중엔 안 바뀌지만 비용이 작아 그냥 둠.
        /// </summary>
        public IReadOnlyList<IItemContainer> CollectAdjacentContainers()
        {
            _adjacent.Clear();
            foreach (var side in DirectionExtensions.All)
            {
                if (side == Facing) continue;
                if (Neighbor(side) is StorageFacility storage) _adjacent.Add(storage.Container);
            }
            return _adjacent;
        }

        public override void OnDayStart()
        {
            _orders.Clear();
            _pending = null;
            LastViolation = null;
        }

        public override void Tick(float dt)
        {
            float now = Ctx.Now;
            FailTimedOutOrders(now);

            if (_pending != null)
            {
                _pending.SecondsLeft -= dt;
                if (_pending.SecondsLeft <= 0f) FinishPick();
                return;   // 바쁜 동안엔 새로 꺼내지 않음 (한 번에 하나)
            }

            TryStartPick();
        }

        // 마감 지난 주문을 실패 처리. 단, 지금 꺼내는 중인 주문은 봐준다(이미 손에 들고 있으니까).
        // 뒤에서부터 도는 이유: 앞에서부터 돌면서 RemoveAt 하면 인덱스가 밀려서 하나씩 건너뛴다.
        private void FailTimedOutOrders(float now)
        {
            for (int i = _orders.Count - 1; i >= 0; i--)
            {
                var order = _orders[i];
                if (!order.IsTimedOut(now) || (_pending != null && _pending.Order == order)) continue;
                _orders.RemoveAt(i);
                Ctx.Events.RaiseOrderFailed(this, order);   // → 만족도 감소
            }
        }

        private void TryStartPick()
        {
            if (_orders.Count == 0) return;
            var containers = CollectAdjacentContainers();
            if (containers.Count == 0) return;

            // 오래된 주문부터, 꺼낼 수 있는 첫 주문을 처리.
            // (맨 앞 주문의 물건이 없다고 전체가 멈추면 답답해서, 뒤 주문이라도 처리한다)
            foreach (var order in _orders)
            {
                var rule = Ctx.Rules.Get(order.Kind);
                var result = Ctx.PickPolicy.Decide(order, rule, containers, Ctx.Settings.PickCost);
                if (!result.Success) continue;

                // 채점은 반드시 꺼내기 "전에": 꺼낸 뒤엔 그 물건이 창고에 없어서 "더 맞는 물건이 있었나" 비교가 틀어진다.
                var violation = Ctx.Judge.Evaluate(result.Item, order, rule, containers);
                result.Source.Take(result.Item);
                _pending = new PendingPick
                {
                    Order = order,
                    Result = result,
                    Violation = violation,
                    SecondsLeft = result.Seconds,
                };
                return;
            }
        }

        // 꺼내기 시간이 끝났을 때: 주문 1개 채움 → 이벤트(보상) → 위반이면 위반 이벤트(감점) → 다 채웠으면 완료.
        private void FinishPick()
        {
            var p = _pending;
            _pending = null;

            p.Order.MarkOneFulfilled();
            Ctx.Events.RaiseItemPicked(this, p.Order, p.Result);

            if (p.Violation != null)
            {
                LastViolation = p.Violation;
                Ctx.Events.RaiseOrderViolated(this, p.Order, p.Violation);
            }

            if (p.Order.IsComplete)
            {
                _orders.Remove(p.Order);
                Ctx.Events.RaiseOrderCompleted(this, p.Order);   // → 돈 지급
            }
        }

        public override void OnDayEnd(List<Item> leftovers)
        {
            if (_pending != null) leftovers?.Add(_pending.Result.Item);   // 들고 있던 물건 반송
            _pending = null;
            // TODO(기획 확인): 하루가 끝날 때 남은 주문을 실패 처리할지. 지금은 감점 없이 비운다.
            _orders.Clear();
        }
    }
}
