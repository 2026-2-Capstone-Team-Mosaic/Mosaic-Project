using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 하루 결산용 통계. 이벤트만 듣고 숫자를 센다. 결과 화면(DayResultView)이 이 값을 읽는다.
    /// </summary>
    /// <remarks>
    /// "이벤트 구독자" 방식이라 출고구·창고 코드는 통계의 존재를 모른다. 통계 항목을 늘려도 그쪽은 안 고친다.
    /// 나중에 AI용 플레이 데이터를 모을 때도 이런 구독자를 하나 더 만들면 된다.
    ///
    /// 구독 해제를 안 하는 이유: DayStats와 GameEvents 둘 다 GameSession이 만들고 같이 사라진다.
    /// 수명이 같으면 해제할 필요가 없다(화면 쪽 View는 수명이 달라서 Unbind에서 -= 한다).
    /// </remarks>
    public sealed class DayStats
    {
        public DayStats(GameEvents events)
        {
            // GameSession과 수명이 같아서 해제하지 않는다 → 람다로 바로 붙임
            events.RunStarted += day => Reset(); // "운영 다시하기"에도 초기화되도록 운영 시작 기준
            events.ItemSpawned += (item, at) => ItemsIn++;
            events.ItemRejected += (item, at) => Rejected++;
            events.ItemDiscarded += (item, at) => Discarded++;
            events.ItemsReturned += count => Returned += count;
            events.OrderDeliveredLate += (o, order) => LateDeliveries++;
            events.OrderCompleted += (o, order) => OrdersCompleted++;
            events.OrderFailed += (o, order) => OrdersFailed++;
            events.OrderDropped += OnDropped;
            events.OrderViolated += (o, order, v) => Violations++;
            events.ItemPicked += OnPicked;   // 할 일이 여러 줄이라 메서드로 뺌
            events.SatisfactionChanged += (value, delta, reason) =>
            {
                // Reset(새 게임·재도전 복원)으로 바뀐 건 오늘 플레이 결과가 아니라서 빼고 센다.
                if (reason != SatisfactionReason.Reset) SatisfactionDelta += delta;
            };
        }

        /// <summary>입고구에 들어온 물건 수(거부된 건 제외).</summary>
        public int ItemsIn { get; private set; }
        /// <summary>입고구가 꽉 차서 거부된 수.</summary>
        public int Rejected { get; private set; }
        /// <summary>창고에서 상해서 버린 수.</summary>
        public int Discarded { get; private set; }
        /// <summary>하루 끝에 반송된 수(창고·벨트에 남아 있던 것).</summary>
        public int Returned { get; private set; }
        public int LateDeliveries { get; private set; }
        public int OrdersCompleted { get; private set; }
        public int OrdersFailed { get; private set; }
        /// <summary>대기 주문이 꽉 차 고객이 돌아간 수(전체).</summary>
        public int OrdersDropped { get; private set; }
        /// <summary>출고구 이름("A"/"B") → 고객이 돌아간 수. 어느 출고구가 밀렸는지 보는 용도.</summary>
        public Dictionary<string, int> DroppedByOutbound { get; } = new Dictionary<string, int>();
        /// <summary>순서 위반 횟수.</summary>
        public int Violations { get; private set; }
        /// <summary>출고한 물건 수.</summary>
        public int ItemsPicked { get; private set; }
        /// <summary>하나씩 뒤지느라 쓴 시간 (출고구 합계). "기본 창고가 느리다"를 숫자로 보여 주는 지표.</summary>
        public float ScanSeconds { get; private set; }
        /// <summary>오늘 만족도 변화량 합.</summary>
        public float SatisfactionDelta { get; private set; }
        /// <summary>찾은 방식별 횟수(맨 앞 / 뒤지기 / 바로 찾기).</summary>
        public Dictionary<PickMethod, int> PickMethodCounts { get; } = new Dictionary<PickMethod, int>();

        private void OnPicked(OutboundFacility outbound, Order order, PickResult result)
        {
            ItemsPicked++;
            ScanSeconds += result.ScanSeconds;
            PickMethodCounts.TryGetValue(result.Method, out int n);   // 없으면 n = 0
            PickMethodCounts[result.Method] = n + 1;
        }

        private void OnDropped(OutboundFacility outbound, Order order)
        {
            OrdersDropped++;
            DroppedByOutbound.TryGetValue(outbound.OutboundId, out int n);
            DroppedByOutbound[outbound.OutboundId] = n + 1;
        }

        /// <summary>전부 0으로. 운영 시작(RunStarted)마다 자동 호출.</summary>
        public void Reset()
        {
            ItemsIn = Rejected = Discarded = Returned = 0;
            LateDeliveries = OrdersCompleted = OrdersFailed = OrdersDropped = Violations = ItemsPicked = 0;
            DroppedByOutbound.Clear();
            ScanSeconds = 0f;
            SatisfactionDelta = 0f;
            PickMethodCounts.Clear();
        }
    }
}
