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
    }
}
