using System;

namespace Mosaic.Core
{
    /// <summary>주문 종류. 새 종류를 넣으려면: 여기 값 추가 → IOrderRule 구현 → OrderRuleRegistry에 등록.</summary>
    public enum OrderKind
    {
        Any,     // ＊ 아무거나
        Fifo,    // 선 선입선출
        Expiry,  // 임 유통기한 임박순
        Shape,   // ◇ 상품 지정
        Lifo,    // 최 최신 입고 우선
    }

    public sealed class Order
    {
        public Order(int id, string outboundId, ItemType itemType, OrderKind kind, ItemShape requiredShape,
                     int quantity, float createdAt, float timeLimit)
        {
            Id = id;
            OutboundId = outboundId;
            ItemType = itemType;
            Kind = kind;
            RequiredShape = requiredShape;
            Quantity = quantity;
            Remaining = quantity;
            CreatedAt = createdAt;
            ExpiresAt = createdAt + timeLimit;
        }

        public int Id { get; }
        public string OutboundId { get; }
        public ItemType ItemType { get; }
        public OrderKind Kind { get; }
        public ItemShape RequiredShape { get; }
        public int Quantity { get; }
        public int Remaining { get; private set; }
        public float CreatedAt { get; }
        public float ExpiresAt { get; }

        public bool DeliveredLate { get; internal set; }
        public bool IsComplete => Remaining <= 0;
        public float TimeLeft(float now) => ExpiresAt - now;
        public bool IsTimedOut(float now) => !IsComplete && now >= ExpiresAt;

        public void MarkOneFulfilled() => Remaining = Math.Max(0, Remaining - 1);

        public override string ToString() => $"Order#{Id}[{OutboundId} {Kind} {ItemType} x{Remaining}/{Quantity}]";
    }
}
