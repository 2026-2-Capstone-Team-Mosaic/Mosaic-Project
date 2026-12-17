using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 5-2: 유통기한 표시는 "그날"이 아니라 "물건마다".
    ///  - 상하는 물건(우유·계란)만 유통기한이 있다
    ///  - 그날 설정에 유통기한이 있으면(예전 Day) 모든 물건에 있다
    ///  - Day 시작 카드의 유통기한 칸은 상하는 물건이 들어오는 날만 보인다
    /// </summary>
    public class ItemLifetimeDisplayTests
    {
        private static DaySettings Day(List<float> lifetimes, params ItemType[] inbound)
        {
            var day = new DaySettings { Lifetimes = lifetimes };
            foreach (var t in inbound) day.Inbound.Add(new InboundPlan { Type = t });
            return day;
        }

        [Test]
        public void OnlyPerishableItems_Expire_WhenDayHasNoLifetimes()
        {
            var items = new ItemCatalog();
            var day = Day(new List<float>(), ItemType.A, ItemType.D);
            Assert.IsFalse(day.ItemExpires(ItemType.A, items), "도서는 안 상함");
            Assert.IsTrue(day.ItemExpires(ItemType.D, items), "우유는 상함");
            Assert.IsTrue(day.ItemExpires(ItemType.E, items), "계란은 상함");
        }

        [Test]
        public void AllItems_Expire_WhenDayHasLifetimes()
        {
            var day = Day(new List<float> { 120f }, ItemType.A);
            Assert.IsTrue(day.ItemExpires(ItemType.A, new ItemCatalog()));
        }

        [Test]
        public void AnyExpires_OnlyWhenPerishableInboundOrDayLifetimes()
        {
            var items = new ItemCatalog();
            Assert.IsFalse(Day(new List<float>(), ItemType.A, ItemType.B).AnyExpires(items));
            Assert.IsTrue(Day(new List<float>(), ItemType.A, ItemType.D).AnyExpires(items));
            Assert.IsTrue(Day(new List<float> { 60f }, ItemType.A).AnyExpires(items));
        }
    }
}
