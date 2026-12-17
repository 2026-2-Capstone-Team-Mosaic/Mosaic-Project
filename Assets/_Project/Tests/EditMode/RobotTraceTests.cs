using System.Collections.Generic;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class RobotTraceTests
    {
        private static GameSession Dispatch()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            session.Placement.TryBuild(session.FindSpec("queue"), new GridPos(0, 2), Direction.Right, out _);
            session.StartRun();
            var storage = (StorageFacility)session.Grid.Get(new GridPos(0, 2));
            storage.TryAccept(TestItems.MakeItem(1, 0, 30), Direction.Left);
            ((OutboundFacility)session.Grid.Get(new GridPos(4, 1))).EnqueueOrder(TestItems.MakeOrder(OrderKind.Any));
            session.Tick(.01f);
            return session;
        }

        [Test]
        public void FifoOrderAndParentsMatchCommittedSteps()
        {
            var session = Dispatch();
            var robot = session.Simulation.Robots[0];
            var trace = robot.LastTrace;
            Assert.AreEqual(RobotState.ToStorage, robot.State);
            Assert.AreEqual(new GridPos(3, 1), trace.Start);
            CollectionAssert.AreEqual(new[] { new GridPos(3, 2), new GridPos(2, 2), new GridPos(1, 2) }, trace.Steps);
            Assert.AreEqual(robot.Next, trace.Steps[0]);
            Assert.AreEqual(trace.Steps.Count, robot.Remaining);
            Assert.Less(trace.DockIndex, trace.Cells.Count - 1);
            var seen = new HashSet<GridPos>();
            for (int i = 0; i < trace.Cells.Count; i++)
            {
                var node = trace.Cells[i];
                Assert.IsTrue(seen.Add(node.Position));
                Assert.IsTrue(session.Grid.IsFree(node.Position));
                if (i == 0) continue;
                Assert.Less(node.ParentIndex, i);
                Assert.GreaterOrEqual(node.ParentIndex, trace.Cells[i - 1].ParentIndex);
                Assert.AreEqual(node.Position, trace.Cells[node.ParentIndex].Position + node.FromParent.Value.ToOffset());
            }
            int parent = trace.DockIndex;
            for (int i = trace.Steps.Count - 1; i >= 0; i--)
            {
                Assert.AreEqual(trace.Steps[i], trace.Cells[parent].Position);
                parent = trace.Cells[parent].ParentIndex;
            }
            Assert.AreEqual(0, parent);
        }

        [Test]
        public void DeliveryKeepsIndependentHistoryUntilGridChanges()
        {
            var session = Dispatch();
            var robot = session.Simulation.Robots[0];
            var first = robot.LastTrace;
            for (int i = 0; i < 500 && robot.OrderId.HasValue; i++)
            {
                var trace = robot.LastTrace;
                if (robot.Remaining > 0)
                    Assert.AreEqual(trace.Steps[trace.Steps.Count - robot.Remaining], robot.Next);
                session.Tick(.05f);
            }
            Assert.AreEqual(RobotState.Idle, robot.State);
            Assert.IsNull(robot.Target);
            Assert.IsNull(robot.Cargo);
            Assert.AreNotEqual(first.SearchId, robot.LastTrace.SearchId);
            Assert.AreEqual(new GridPos(1, 2), first.Dock);
            session.Grid.Block(new GridPos(6, 0));
            Assert.IsNull(robot.LastTrace);
        }
    }
}
