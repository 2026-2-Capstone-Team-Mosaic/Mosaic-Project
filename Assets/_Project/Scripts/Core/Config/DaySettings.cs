    using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>하루치 기획 데이터. 유니티에서는 DayDefinition 에셋 하나 = Day 하나.</summary>
    [Serializable]
    public class DaySettings
    {
        public int Day = 1;
        public float DurationSeconds = 120f;
        /// <summary>이 날 시작할 때 주는 지원금.</summary>
        public int Subsidy;
        /// <summary>이 날 "새로" 열리는 설비 Id. 이전 날 해금분은 자동으로 누적된다.</summary>
        public List<string> UnlockFacilityIds = new List<string>();
        /// <summary>유통기한 종류(초). 물건마다 이 중 하나가 무작위로 붙는다.</summary>
        public List<float> Lifetimes = new List<float> { 120f };
        /// <summary>모양 배지 표시 여부(Day 5부터). 모양 값 자체는 항상 붙는다(난수 흐름 유지).</summary>
        public bool ShowShapes;
        public List<ItemShape> Shapes = new List<ItemShape>
        {
            ItemShape.Circle, ItemShape.Triangle, ItemShape.Square,
            ItemShape.Diamond, ItemShape.Star, ItemShape.Heart,
        };

        public List<InboundPlan> Inbound = new List<InboundPlan>();
        public List<OutboundOrderPlan> Orders = new List<OutboundOrderPlan>();

        public DaySettings Clone()
        {
            var copy = (DaySettings)MemberwiseClone();
            copy.UnlockFacilityIds = new List<string>(UnlockFacilityIds);
            copy.Lifetimes = new List<float>(Lifetimes);
            copy.Shapes = new List<ItemShape>(Shapes);
            copy.Inbound = new List<InboundPlan>(Inbound);
            copy.Orders = new List<OutboundOrderPlan>();
            foreach (var o in Orders) copy.Orders.Add(o.Clone());
            return copy;
        }
    }

    /// <summary>입고 계획: 하루 중 [Start, End] 구간(하루 길이 대비 비율)에 Count개를 들여보낸다.</summary>
    [Serializable]
    public class InboundPlan
    {
        public ItemType Type = ItemType.A;
        public int Count = 20;
        public float StartFraction = 0f;
        public float EndFraction = 0.6f;
    }

    /// <summary>출고구 하나의 주문 계획.</summary>
    [Serializable]
    public class OutboundOrderPlan
    {
        public string OutboundId = "A";
        public ItemType ItemType = ItemType.A;
        public int OrderCount = 8;
        public int MinQuantity = 1;
        public int MaxQuantity = 3;
        public float TimeLimit = 25f;
        public float StartFraction = 0.3f;
        public float EndFraction = 0.9f;
        public List<OrderWeight> Mix = new List<OrderWeight> { new OrderWeight() };

        public OutboundOrderPlan Clone()
        {
            var copy = (OutboundOrderPlan)MemberwiseClone();
            copy.Mix = new List<OrderWeight>();
            foreach (var w in Mix) copy.Mix.Add(new OrderWeight { Kind = w.Kind, Weight = w.Weight });
            return copy;
        }
    }

    [Serializable]
    public class OrderWeight
    {
        public OrderKind Kind = OrderKind.Any;
        public float Weight = 1f;
    }
}
