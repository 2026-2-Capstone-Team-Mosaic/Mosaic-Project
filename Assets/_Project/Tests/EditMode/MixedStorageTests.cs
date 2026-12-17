using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// Day 재설계 3-2단계 충돌 규칙: 물건 종류가 섞인 창고는 맨 앞만 보지 않고 하나씩 뒤진다(느림).
    /// 한 종류만 든 창고는 지금처럼 맨 앞만 본다.
    /// </summary>
    public class MixedStorageTests
    {
        private static readonly PickCostModel Cost = new PickCostModel();
        private static readonly OrderRuleRegistry Rules = OrderRuleRegistry.CreateDefault();

        [Test]
        public void MixedStack_ScansPastOtherTypeOnTop()
        {
            // 아래부터 도서1, 도서2, 우유3(맨 위). 도서 최신 입고 주문.
            var s = new StackContainer(10);
            s.TryInsert(TestItems.MakeItem(1, 0f, 100f, ItemType.A));
            s.TryInsert(TestItems.MakeItem(2, 1f, 100f, ItemType.A));
            s.TryInsert(TestItems.MakeItem(3, 2f, 100f, ItemType.D));
            Assert.IsTrue(s.HoldsMixedTypes());

            var p = s.Propose(Rules.Get(OrderKind.Lifo), TestItems.MakeOrder(OrderKind.Lifo), Cost);

            Assert.AreEqual(PickMethod.Scan, p.Method, "섞였으면 뒤진다");
            Assert.AreEqual(2, p.Candidate?.Id, "우유를 건너뛰고 가장 최근 도서");
            Assert.AreEqual(3, p.CheckedCount, "최신 입고는 순서가 있는 주문이라 끝까지 본다");
            Assert.AreEqual(3 * Cost.ScanSecondsPerItem, p.SearchSeconds, 1e-5f, "확인 시간 = 본 개수 × 뒤지기 시간");
        }

        [Test]
        public void SingleTypeStack_StillLooksAtFrontOnly()
        {
            var s = new StackContainer(10);
            s.TryInsert(TestItems.MakeItem(1, 0f, 100f, ItemType.A));
            s.TryInsert(TestItems.MakeItem(2, 1f, 100f, ItemType.A));
            Assert.IsFalse(s.HoldsMixedTypes());

            var p = s.Propose(Rules.Get(OrderKind.Lifo), TestItems.MakeOrder(OrderKind.Lifo), Cost);

            Assert.AreEqual(PickMethod.FrontOnly, p.Method);
            Assert.AreEqual(2, p.Candidate?.Id);
            Assert.AreEqual(Cost.PeekSeconds, p.SearchSeconds, 1e-5f);
        }

        [Test]
        public void MixedQueue_FifoOrderGetsOldestOfOrderedType()
        {
            // 큐 앞부터 우유1, 도서2, 도서3. 도서 선입선출 → 도서2.
            var q = new QueueContainer(10);
            q.TryInsert(TestItems.MakeItem(1, 0f, 100f, ItemType.D));
            q.TryInsert(TestItems.MakeItem(2, 1f, 100f, ItemType.A));
            q.TryInsert(TestItems.MakeItem(3, 2f, 100f, ItemType.A));

            var p = q.Propose(Rules.Get(OrderKind.Fifo), TestItems.MakeOrder(OrderKind.Fifo), Cost);

            Assert.AreEqual(PickMethod.Scan, p.Method);
            Assert.AreEqual(2, p.Candidate?.Id);
        }
    }
}
