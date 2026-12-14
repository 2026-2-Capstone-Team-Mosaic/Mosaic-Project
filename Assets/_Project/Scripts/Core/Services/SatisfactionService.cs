using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 고객 만족도(체력 같은 것). 0이 되면 게임 오버(RunPhase가 IsDepleted를 확인).
    /// 이벤트만 듣고 점수를 바꾼다 — 출고구·창고는 만족도의 존재를 모른다.
    /// 감점 규칙이 바뀌면 이 파일(과 BalanceSettings.Satisfaction)만 보면 된다.
    /// </summary>
    /// <remarks>
    /// 알려진 문제: 감점이 "건당 고정"이라 맵을 크게 쓰면(출고 건수가 많으면) 감점 누적이 너무 빨라질 수 있다.
    /// 큰 맵으로 확장할 때 비율 기반 감점 등을 검토할 것.
    /// </remarks>
    public sealed class SatisfactionService
    {
        private readonly GameEvents _events;
        private readonly SatisfactionSettings _s;

        public SatisfactionService(GameEvents events, SatisfactionSettings settings)
        {
            _events = events;
            _s = settings;

            // 어떤 일에 얼마나 오르내리는지 한눈에. 값은 전부 BalanceSettings.Satisfaction에 있다(대부분 음수).
            // GameSession과 수명이 같아서 해제하지 않는다 → 람다로 바로 붙임
            events.OrderCompleted += (o, order) =>
            {
                if (order.DeliveredLate) Apply(_s.LateDelivery, SatisfactionReason.LateDelivery);
                else Apply(_s.OrderCompleted, SatisfactionReason.OrderCompleted);
            };
            events.OrderFailed += (o, order) => Apply(_s.OrderFailed, SatisfactionReason.OrderFailed);
            events.OrderDropped += (o, order) => Apply(_s.OrderDropped, SatisfactionReason.OrderDropped);
            events.OrderViolated += (o, order, v) => Apply(_s.GetViolationPenalty(v.Kind), SatisfactionReason.Violation);
            events.ItemDiscarded += (item, at) => Apply(_s.Discarded, SatisfactionReason.Discarded);
            events.ItemRejected += (item, at) => Apply(_s.Rejected, SatisfactionReason.Rejected);
            events.UpkeepDebt += debt => Apply(debt * _s.PerUpkeepDebt, SatisfactionReason.UpkeepDebt);   // 못 낸 돈에 비례
        }

        /// <summary>현재 만족도. 0 ~ Max.</summary>
        public float Value { get; private set; }

        /// <summary>바닥났나(게임 오버 조건).</summary>
        public bool IsDepleted => Value <= 0f;

        /// <summary>
        /// 만족도 변경. 0 ~ Max 범위로 자른다. 실제로 값이 바뀐 경우에만 이벤트
        /// (이미 0인데 또 감점되면 이벤트 없음 → 화면에 "-2"가 의미 없이 뜨지 않게).
        /// </summary>
        public void Apply(float delta, SatisfactionReason reason)
        {
            if (delta == 0f) return;
            float before = Value;
            Value = Math.Max(0f, Math.Min(_s.Max, Value + delta));
            if (Value != before) _events.RaiseSatisfactionChanged(Value, Value - before, reason);
        }

        /// <summary>새 게임·스냅샷 복원용. 이유는 Reset으로 보내서 통계(DayStats)가 무시하게 한다.</summary>
        internal void SetValue(float value)
        {
            float delta = value - Value;
            Value = value;
            _events.RaiseSatisfactionChanged(Value, delta, SatisfactionReason.Reset);
        }
    }
}
