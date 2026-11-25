using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    // 실행: Unity 메뉴 Window → General → Test Runner → EditMode 탭 → Run All.
    // EditMode 테스트 = 플레이 버튼 없이 에디터에서 바로 도는 테스트. Core가 일반 C# 클래스라 가능하다.
    // [Test]가 붙은 메서드 하나 = 테스트 하나. Assert.AreEqual(기대값, 실제값)이 틀리면 실패로 표시된다.

    /// <summary>
    /// 창고 자료구조 5종이 "주문을 보고 무엇을 내놓는가"를 확인한다.
    /// 핵심 규칙: 큐·스택·힙은 맨 앞만 내놓는다(상품 지정만 예외로 뒤짐), 기본 창고는 뒤진다, 해시는 모양으로 바로 찾는다.
    /// 시간 비용(PickCostModel)이 기대대로 붙는지도 같이 본다.
    /// </summary>
    public class ContainerTests
    {
        private static readonly PickCostModel Cost = new PickCostModel();
        private static readonly OrderRuleRegistry Rules = OrderRuleRegistry.CreateDefault();

        private static ContainerProposal Propose(IItemContainer c, OrderKind kind, ItemShape shape = ItemShape.None)
            => c.Propose(Rules.Get(kind), TestItems.MakeOrder(kind, shape), Cost);

        [Test]
        public void Queue_OffersOldestFirst()
        {
            var q = new QueueContainer(10);
            q.TryInsert(TestItems.MakeItem(1, 0f, 100f));
            q.TryInsert(TestItems.MakeItem(2, 1f, 10f));

            var p = Propose(q, OrderKind.Expiry); // 임박순이어도 큐는 맨 앞만 내놓는다
            Assert.AreEqual(1, p.Candidate.Id);
            Assert.AreEqual(PickMethod.FrontOnly, p.Method);
        }

        [Test]
        public void Stack_OffersNewestFirst()
        {
            var s = new StackContainer(10);
            s.TryInsert(TestItems.MakeItem(1, 0f, 100f));
            s.TryInsert(TestItems.MakeItem(2, 1f, 100f));
            Assert.AreEqual(2, Propose(s, OrderKind.Lifo).Candidate.Id);
        }

        [Test]
        public void Heap_OffersMostUrgent_AndChargesSiftTime()
        {
            var h = new HeapContainer(10);
            h.TryInsert(TestItems.MakeItem(1, 0f, 100f));
            h.TryInsert(TestItems.MakeItem(2, 1f, 20f));
            h.TryInsert(TestItems.MakeItem(3, 2f, 50f));

            var p = Propose(h, OrderKind.Expiry);
            Assert.AreEqual(2, p.Candidate.Id);
            Assert.IsTrue(p.TakeSeconds > Cost.TakeSeconds);

            h.Take(p.Candidate);
            Assert.AreEqual(3, Propose(h, OrderKind.Expiry).Candidate.Id);
        }

        [Test]
        public void Basic_ScansAll_ForPriorityOrders()
        {
            var b = new BasicContainer(10);
            for (int i = 1; i <= 5; i++) b.TryInsert(TestItems.MakeItem(i, i, 100f));

            var p = Propose(b, OrderKind.Fifo);
            Assert.AreEqual(1, p.Candidate.Id);
            Assert.AreEqual(5, p.CheckedCount);
            Assert.AreEqual(PickMethod.Scan, p.Method);
        }

        [Test]
        public void FrontOnlyContainers_ScanForShapeOrders()
        {
            var q = new QueueContainer(10);
            q.TryInsert(TestItems.MakeItem(1, 0f, 100f, shape: ItemShape.Circle));
            q.TryInsert(TestItems.MakeItem(2, 1f, 100f, shape: ItemShape.Star));

            var p = Propose(q, OrderKind.Shape, ItemShape.Star);
            Assert.AreEqual(2, p.Candidate.Id);
            Assert.AreEqual(PickMethod.Scan, p.Method);
        }

        [Test]
        public void Hash_LooksUpShapeDirectly()
        {
            var h = new HashContainer(10);
            for (int i = 1; i <= 6; i++)
                h.TryInsert(TestItems.MakeItem(i, i, 100f, shape: i == 6 ? ItemShape.Heart : ItemShape.Circle));

            var p = Propose(h, OrderKind.Shape, ItemShape.Heart);
            Assert.AreEqual(6, p.Candidate.Id);
            Assert.AreEqual(PickMethod.DirectLookup, p.Method);
        }

        [Test]
        public void Container_RespectsCapacity()
        {
            var q = new QueueContainer(2);
            Assert.IsTrue(q.TryInsert(TestItems.MakeItem(1, 0f, 1f)));
            Assert.IsTrue(q.TryInsert(TestItems.MakeItem(2, 0f, 1f)));
            Assert.IsFalse(q.TryInsert(TestItems.MakeItem(3, 0f, 1f)));
        }

        [Test]
        public void RemoveWhere_RemovesExpired()
        {
            var h = new HeapContainer(10);
            h.TryInsert(TestItems.MakeItem(1, 0f, 5f));
            h.TryInsert(TestItems.MakeItem(2, 0f, 50f));
            var removed = new List<Item>();
            h.RemoveWhere(i => i.IsExpired(10f), removed);
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(1, h.Count);
        }
    }
}
