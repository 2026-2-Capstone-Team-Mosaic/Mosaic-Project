using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 2단계: 주문 방식과 유통기한이 물건 목록(BalanceSettings.Items)을 따르는가.
    ///  - 출고구 계획의 Mix가 비면 → 그 물건의 고정 주문 방식
    ///  - Mix가 있으면 → 지금처럼 비율대로(기존 Day 호환)
    ///  - 상하는 물건(우유) → 물건 목록의 유통기한, 아니면 → 그날 설정의 유통기한
    /// </summary>
    public class ItemOrderRuleTests
    {
        private static OutboundOrderPlan Plan(ItemType type, List<OrderWeight> mix) => new OutboundOrderPlan
        {
            OutboundId = "A", ItemType = type, OrderCount = 20,
            MinQuantity = 1, MaxQuantity = 1, TimeLimit = 30f,
            StartFraction = 0f, EndFraction = 0f,
            Mix = mix,
        };

        private static List<Order> RunOrders(params OutboundOrderPlan[] plans)
        {
            var day = TestWorld.Day1();
            day.Inbound = new List<InboundPlan>();
            day.Orders = plans.ToList();

            var s = TestWorld.CreateSession(day);
            var orders = new List<Order>();
            s.Events.OrderCreated += o => orders.Add(o);
            s.Events.OrderDropped += (outbound, o) => orders.Add(o);   // 상한 넘어 돌아간 주문도 방식은 정해져 있음
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);
            return orders;
        }

        [Test]
        public void EmptyMix_UsesItemOrderKind()
        {
            var orders = RunOrders(Plan(ItemType.D, new List<OrderWeight>()));   // 우유

            Assert.AreEqual(20, orders.Count);
            Assert.IsTrue(orders.All(o => o.Kind == OrderKind.Expiry), "우유 주문은 전부 임박순");
        }

        [Test]
        public void Mix_StillOverridesItemOrderKind()
        {
            var mix = new List<OrderWeight> { new OrderWeight { Kind = OrderKind.Any, Weight = 1f } };
            var orders = RunOrders(Plan(ItemType.D, mix));

            Assert.AreEqual(20, orders.Count);
            Assert.IsTrue(orders.All(o => o.Kind == OrderKind.Any), "Mix가 있으면 Mix를 따른다");
        }

        [Test]
        public void Lifetime_PerishableFromCatalog_OthersFromDay()
        {
            var day = TestWorld.Day1();
            day.Lifetimes = new List<float> { 100f };
            day.Orders = new List<OutboundOrderPlan>();
            day.Inbound = new List<InboundPlan>
            {
                new InboundPlan { Type = ItemType.D, Count = 10, StartFraction = 0f, EndFraction = 0f },   // 우유
                new InboundPlan { Type = ItemType.A, Count = 10, StartFraction = 0f, EndFraction = 0f },   // 도서
            };

            var s = TestWorld.CreateSession(day);
            var items = new List<Item>();
            s.Events.ItemSpawned += (item, inbound) => items.Add(item);
            s.Events.ItemRejected += (item, inbound) => items.Add(item);   // 입고구가 막혀도 유통기한은 정해져 있음
            s.StartNewGame();
            Assert.IsTrue(s.StartRun());
            for (int i = 0; i < 20; i++) s.Tick(s.Settings.TickSeconds);

            var milkLives = s.Settings.Items.Find(ItemType.D).Lifetimes;
            var milk = items.Where(i => i.Type == ItemType.D).ToList();
            var books = items.Where(i => i.Type == ItemType.A).ToList();
            Assert.IsNotEmpty(milk, "우유가 들어와야 의미 있음");
            Assert.IsNotEmpty(books, "도서가 들어와야 의미 있음");
            Assert.IsTrue(milk.All(i => milkLives.Contains(i.Lifetime)), "우유 = 물건 목록의 유통기한");
            Assert.IsTrue(books.All(i => i.Lifetime == 100f), "도서 = 그날 설정의 유통기한");
            Assert.IsTrue(milk.All(i => i.Label == "우유"), "입고된 물건은 물건 목록의 이름으로 보인다");
            Assert.IsTrue(books.All(i => i.Label == "도서"));
        }
    }
}
