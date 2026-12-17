using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    /// <summary>
    /// 분류 교차로 출구에 붙여 그린 벨트는 입력을 분류 교차로 쪽에서 받아야 한다.
    /// (도구 방향이 오른쪽인 채로 출구 칸에서 옆으로 그리면 입력이 빈 왼쪽 칸을 향해 물건이 막혔다.)
    /// </summary>
    public sealed class SorterOutletBeltTests
    {
        [Test]
        public void BeltDrawnFromSorterExit_TakesInputFromSorter()
        {
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var placement = session.Placement;
            var sorter = (RoutingSorterFacility)placement.PlaceStarting(
                TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter), new GridPos(2, 1), Direction.Right, null);
            sorter.SetRoute(Direction.Down, 1);

            var stroke = new GridPlacementStroke(placement, session.Grid);
            stroke.BeginConveyorStroke(session.FindSpec("belt"), 2.5, 0.5, Direction.Right);
            stroke.ContinueStroke(3.5, 0.5, Direction.Right);
            stroke.EndStroke();

            var first = (BeltFacility)session.Grid.Get(new GridPos(2, 0));
            Assert.AreEqual(Direction.Up, first.Flow.InputSide, "출구 칸 벨트의 입력은 분류 교차로 쪽");
            Assert.AreEqual(Direction.Right, first.Flow.OutputSide);
        }

        [Test]
        public void BeltDrawnDownFromSorterExitThenTurned_TakesInputFromSorter()
        {
            // 게임에서 막힌 모양: 출구 칸에서 아래로 내려간 뒤 오른쪽으로 꺾는다(도구 방향은 오른쪽).
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var placement = session.Placement;
            var sorter = (RoutingSorterFacility)placement.PlaceStarting(
                TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter), new GridPos(2, 2), Direction.Right, null);
            // 방향 설정은 벨트를 다 그린 뒤에 한다(실제 플레이 순서).

            var stroke = new GridPlacementStroke(placement, session.Grid);
            stroke.BeginConveyorStroke(session.FindSpec("belt"), 2.5, 1.5, Direction.Right);
            stroke.ContinueStroke(2.5, 0.5, Direction.Right);
            stroke.ContinueStroke(3.5, 0.5, Direction.Right);
            stroke.EndStroke();

            var first = (BeltFacility)session.Grid.Get(new GridPos(2, 1));
            Assert.AreEqual(Direction.Up, first.Flow.InputSide, "출구 칸 벨트의 입력은 분류 교차로 쪽");
            Assert.AreEqual(Direction.Down, first.Flow.OutputSide);

            sorter.SetRoute(Direction.Down, 1);
            Assert.IsTrue(first.TryAccept(TestItems.MakeItem(1, 0f, 100f, ItemType.A), Direction.Up), "분류 교차로에서 내려온 물건을 받는다");
        }

        [Test]
        public void BeltDrawnIntoSorter_StillFeedsIt()
        {
            // 분류 교차로 쪽으로 그린 벨트(입구로 들어가는 벨트)는 분류기에서 받지 않고 분류기로 보낸다.
            var session = TestWorld.CreateSession();
            session.StartNewGame();
            var placement = session.Placement;
            placement.PlaceStarting(TestWorld.Spec("sorter.type", FacilityTypeKeys.TypeSorter), new GridPos(3, 2), Direction.Right, null);

            var stroke = new GridPlacementStroke(placement, session.Grid);
            stroke.BeginConveyorStroke(session.FindSpec("belt"), 1.5, 2.5, Direction.Right);
            stroke.ContinueStroke(2.5, 2.5, Direction.Right);
            stroke.EndStroke();

            var last = (BeltFacility)session.Grid.Get(new GridPos(2, 2));
            Assert.AreEqual(Direction.Right, last.Flow.OutputSide, "분류 교차로 쪽으로 보낸다");
        }
    }
}
