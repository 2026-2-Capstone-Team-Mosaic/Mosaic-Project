using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 개발용: 주요 게임 이벤트를 유니티 Console 창에 찍는다.
    /// 주문 레일·인스펙터 UI가 생기기 전에 "출고구가 뭘 꺼냈고 왜 위반인지"를 확인하는 용도.
    /// 이벤트를 듣기만 하므로 이 클래스를 붙이거나 떼어도 게임 코드는 하나도 안 바뀐다.
    /// </summary>
    public sealed class DebugEventLogger : MonoBehaviour, ISessionView
    {
        [Tooltip("주문 도착·완료·실패")]
        [SerializeField] private bool logOrders = true;
        [Tooltip("물건 하나 꺼낼 때마다(많아서 기본 꺼짐)")]
        [SerializeField] private bool logPicks;
        [Tooltip("순서 위반과 이유")]
        [SerializeField] private bool logViolations = true;
        [Tooltip("유통기한 폐기, 입고 거부")]
        [SerializeField] private bool logItemLoss = true;
        [Tooltip("단계 전환(Build → Run …)")]
        [SerializeField] private bool logPhases = true;

        private ViewContext _ctx;

        // 로그 앞에 붙일 게임 속 시각.
        private float Now => _ctx != null ? _ctx.Session.Simulation.Now : 0f;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            var e = context.Events;
            e.PhaseChanged += OnPhaseChanged;
            e.OrderCreated += OnOrderCreated;
            e.OrderCompleted += OnOrderCompleted;
            e.OrderFailed += OnOrderFailed;
            e.OrderDropped += OnOrderDropped;
            e.ItemPicked += OnItemPicked;
            e.OrderViolated += OnOrderViolated;
            e.ItemDiscarded += OnItemDiscarded;
            e.ItemRejected += OnItemRejected;
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                var e = _ctx.Events;
                e.PhaseChanged -= OnPhaseChanged;
                e.OrderCreated -= OnOrderCreated;
                e.OrderCompleted -= OnOrderCompleted;
                e.OrderFailed -= OnOrderFailed;
                e.OrderDropped -= OnOrderDropped;
                e.ItemPicked -= OnItemPicked;
                e.OrderViolated -= OnOrderViolated;
                e.ItemDiscarded -= OnItemDiscarded;
                e.ItemRejected -= OnItemRejected;
            }
            _ctx = null;
        }

        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to)
        {
            if (logPhases) Debug.Log($"[Day {_ctx.Session.CurrentDay}] {from} → {to}");
        }

        private void OnOrderCreated(Order order)
        {
            if (logOrders) Debug.Log($"[{Now,6:0.0}s] 주문 도착 {order}");
        }

        private void OnOrderCompleted(OutboundFacility outbound, Order order)
        {
            if (logOrders) Debug.Log($"[{Now,6:0.0}s] 주문 완료 {order}");
        }

        private void OnOrderFailed(OutboundFacility outbound, Order order)
        {
            if (logOrders) Debug.LogWarning($"[{Now,6:0.0}s] 주문 실패(시간 초과) {order}");
        }

        private void OnOrderDropped(OutboundFacility outbound, Order order)
        {
            if (logOrders) Debug.LogWarning($"[{Now,6:0.0}s] 고객이 돌아감(대기 주문 꽉 참) @{outbound.OutboundId} {order}");
        }

        private void OnItemPicked(OutboundFacility outbound, Order order, PickResult result)
        {
            if (logPicks)
                Debug.Log($"[{Now,6:0.0}s] {outbound.OutboundId} 꺼냄 {result.Item.UnitLabel} " +
                          $"({result.Source.TypeKey}, {result.Method}, {result.Seconds:0.00}초)");
        }

        private void OnOrderViolated(OutboundFacility outbound, Order order, OrderViolation violation)
        {
            if (logViolations) Debug.LogWarning($"[{Now,6:0.0}s] 순서 위반 @{outbound.OutboundId}: {violation.Reason}");
        }

        private void OnItemDiscarded(Item item, Facility where)
        {
            if (logItemLoss) Debug.Log($"[{Now,6:0.0}s] 폐기(유통기한) {item.UnitLabel} @{where}");
        }

        private void OnItemRejected(Item item, InboundFacility inbound)
        {
            if (logItemLoss) Debug.LogWarning($"[{Now,6:0.0}s] 입고 거부 {item.UnitLabel}");
        }
    }
}
