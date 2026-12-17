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
        /// <summary>
        /// 유통기한 종류(초). 물건마다 이 중 하나가 무작위로 붙는다.
        /// 비우면 "유통기한 없는 날": 사실상 안 상하고(9999초), 화면에서 유통기한 색·남은 시간을 숨긴다.
        /// </summary>
        public List<float> Lifetimes = new List<float> { 120f };

        /// <summary>이 날 물건에 유통기한이 있는가(Lifetimes가 비어 있지 않은가).</summary>
        public bool HasLifetimes => Lifetimes != null && Lifetimes.Count > 0;

        /// <summary>
        /// 이 날 들어오는 이 종류 물건에 유통기한이 있는가. 상하는 물건(우유·계란)이거나,
        /// 그날 설정에 유통기한이 있으면(예전 Day·플레이그라운드) 있다. 입고 때 유통기한 뽑는 규칙과 같다.
        /// </summary>
        public bool ItemExpires(ItemType type, ItemCatalog items)
            => HasLifetimes || (items?.Find(type)?.IsPerishable ?? false);

        /// <summary>이 날 유통기한 있는 물건이 하나라도 들어오는가. Day 시작 카드의 유통기한 칸 표시용.</summary>
        public bool AnyExpires(ItemCatalog items)
            => HasLifetimes || (Inbound != null && Inbound.Exists(p => items?.Find(p.Type)?.IsPerishable ?? false));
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

    /// <summary>
    /// 입고·주문 시각을 [Start, End] 구간 안에서 어떻게 퍼뜨릴지.
    /// 실제 뽑기는 ScheduleTiming.Sample.
    /// </summary>
    public enum ScheduleDistribution
    {
        /// <summary>구간 안에서 고르게. 테스트·디버그용.</summary>
        Uniform,
        /// <summary>
        /// 사인파 밀도: 1 + 진폭 × sin(2π × (t/하루길이 − 위상)). 주기 = 하루 길이(웹 v2와 같음).
        /// 위상 0이면 하루 1/4 지점에 몰리고 3/4 지점에 거의 없음, 위상 0.5면 반대.
        /// </summary>
        Sine,
    }

    /// <summary>입고 계획: 하루 중 [Start, End] 구간(하루 길이 대비 비율)에 Count개를 들여보낸다.</summary>
    [Serializable]
    public class InboundPlan
    {
        public ItemType Type = ItemType.A;
        public int Count = 20;
        public float StartFraction = 0f;
        public float EndFraction = 0.6f;

        /// <summary>구간 안에서 시각을 퍼뜨리는 방식. 웹 기준은 Sine.</summary>
        public ScheduleDistribution Distribution = ScheduleDistribution.Uniform;
        /// <summary>사인파 위상(하루 길이 대비 비율). 입고는 0 → 하루 전반에 몰림.</summary>
        public float SinePhase = 0f;
        /// <summary>사인파 진폭. 1이면 가장 적은 시각에 밀도 0, 0이면 균등과 같음.</summary>
        public float SineAmplitude = 1f;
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

        /// <summary>구간 안에서 시각을 퍼뜨리는 방식. 웹 기준은 Sine.</summary>
        public ScheduleDistribution Distribution = ScheduleDistribution.Uniform;
        /// <summary>사인파 위상(하루 길이 대비 비율). 주문은 0.5 → 하루 후반에 몰림(입고와 반대).</summary>
        public float SinePhase = 0.5f;
        /// <summary>사인파 진폭. 1이면 가장 적은 시각에 밀도 0, 0이면 균등과 같음.</summary>
        public float SineAmplitude = 1f;

        public List<OrderWeight> Mix = new List<OrderWeight> { new OrderWeight() };

        /// <summary>
        /// 주문 종류별 수량 덮어쓰기(예: 상품 지정만 1~2개). 목록에 없는 종류는 MinQuantity~MaxQuantity.
        /// </summary>
        public List<OrderQuantityOverride> QuantityOverrides = new List<OrderQuantityOverride>();

        /// <summary>이 종류 주문의 수량 범위(양 끝 포함).</summary>
        public void GetQuantityRange(OrderKind kind, out int min, out int max)
        {
            min = MinQuantity;
            max = MaxQuantity;
            if (QuantityOverrides == null) return;
            foreach (var o in QuantityOverrides)
            {
                if (o.Kind != kind) continue;
                min = o.MinQuantity;
                max = o.MaxQuantity;
                return;
            }
        }

        public OutboundOrderPlan Clone()
        {
            var copy = (OutboundOrderPlan)MemberwiseClone();
            copy.Mix = new List<OrderWeight>();
            foreach (var w in Mix) copy.Mix.Add(new OrderWeight { Kind = w.Kind, Weight = w.Weight });
            copy.QuantityOverrides = new List<OrderQuantityOverride>();
            if (QuantityOverrides != null)
                foreach (var q in QuantityOverrides)
                    copy.QuantityOverrides.Add(new OrderQuantityOverride { Kind = q.Kind, MinQuantity = q.MinQuantity, MaxQuantity = q.MaxQuantity });
            return copy;
        }
    }

    /// <summary>QuantityOverrides의 한 줄: "이 종류 주문은 수량을 Min~Max개로".</summary>
    [Serializable]
    public class OrderQuantityOverride
    {
        public OrderKind Kind = OrderKind.Shape;
        public int MinQuantity = 1;
        public int MaxQuantity = 2;
    }

    [Serializable]
    public class OrderWeight
    {
        public OrderKind Kind = OrderKind.Any;
        public float Weight = 1f;
    }
}
