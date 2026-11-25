using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    // 실행: Unity 메뉴 Window → General → Test Runner → EditMode 탭 → Run All.
    // EditMode 테스트 = 플레이 버튼 없이 에디터에서 바로 도는 테스트. Core가 일반 C# 클래스라 가능하다.
    // [Test]가 붙은 메서드 하나 = 테스트 하나. Assert.AreEqual(기대값, 실제값)이 틀리면 실패로 표시된다.

    /// <summary>
    /// 꺼내기 정책(SequentialPickPolicy)과 심판(OrderJudge)을 확인한다.
    ///  - 큐 맨 앞이 가장 임박한 게 아니면 임박순 주문에서 위반으로 잡히는가
    ///  - 선입선출 주문을 큐에서 꺼내면 위반이 아닌가
    ///  - 창고 여러 개의 후보를 비교하고 확인 시간을 합산하는가
    /// </summary>
    public class PickingTests
    {
        private static readonly PickCostModel Cost = new PickCostModel();
        private static readonly OrderRuleRegistry Rules = OrderRuleRegistry.CreateDefault();

        [Test]
        public void Judge_FlagsExpiryViolation_WhenQueueFrontIsNotMostUrgent()
        {
            var q = new QueueContainer(10);
            q.TryInsert(TestItems.MakeItem(1, 0f, 120f)); // 먼저 들어왔지만 늦게 상함
            q.TryInsert(TestItems.MakeItem(2, 1f, 40f));  // 진짜 정답

            var order = TestItems.MakeOrder(OrderKind.Expiry);
            var rule = Rules.Get(OrderKind.Expiry);
            var containers = new List<IItemContainer> { q };

            var result = new SequentialPickPolicy().Decide(order, rule, containers, Cost);
            var violation = new OrderJudge().Evaluate(result.Item, order, rule, containers);

            Assert.AreEqual(1, result.Item.Id);
            Assert.IsNotNull(violation);
            Assert.AreEqual(2, violation.Expected.Id);
        }

        [Test]
        public void Judge_NoViolation_ForFifoFromQueue()
        {
            var q = new QueueContainer(10);
            q.TryInsert(TestItems.MakeItem(1, 0f, 120f));
            q.TryInsert(TestItems.MakeItem(2, 1f, 40f));

            var order = TestItems.MakeOrder(OrderKind.Fifo);
            var rule = Rules.Get(OrderKind.Fifo);
            var containers = new List<IItemContainer> { q };

            var result = new SequentialPickPolicy().Decide(order, rule, containers, Cost);
            Assert.IsNull(new OrderJudge().Evaluate(result.Item, order, rule, containers));
        }

        [Test]
        public void Policy_ComparesCandidatesAcrossContainers_AndSumsSearchTime()
        {
            var q1 = new QueueContainer(10);
            var q2 = new QueueContainer(10);
            q1.TryInsert(TestItems.MakeItem(1, 5f, 100f));
            q2.TryInsert(TestItems.MakeItem(2, 1f, 100f)); // 더 먼저 들어옴

            var result = new SequentialPickPolicy().Decide(
                TestItems.MakeOrder(OrderKind.Fifo), Rules.Get(OrderKind.Fifo),
                new List<IItemContainer> { q1, q2 }, Cost);

            Assert.AreEqual(2, result.Item.Id);
            Assert.AreSame(q2, result.Source);
            Assert.AreEqual(Cost.PeekSeconds * 2 + Cost.TakeSeconds, result.Seconds, 0.0001f);
        }
    }
}
