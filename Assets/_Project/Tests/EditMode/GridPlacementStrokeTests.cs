using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class GridPlacementStrokeTests
    {
        private GridPlacementMap _map;
        private GridPlacementService _service;
        private GridPlacementStroke _stroke;

        [SetUp]
        public void SetUp()
        {
            _map = new GridPlacementMap(12, 8);
            _service = new GridPlacementService(_map, new GameEvents()) { IsBuildAllowed = true };
            _stroke = new GridPlacementStroke(_service);
        }

        [Test]
        public void ImmediateDrag_ShortensDetourThatOnlyTouchesCellEdges()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            stroke.BeginStroke(GridStrokeAction.Place, 0.5, 1.9, Direction.Right);
            stroke.ContinueStroke(1.1, 1.9, Direction.Right);
            stroke.ContinueStroke(1.1, 2.1, Direction.Up);
            stroke.ContinueStroke(2.5, 2.1, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(1));

            stroke.ContinueStroke(2.5, 1.5, Direction.Down);
            Assert.That(_map.Count, Is.EqualTo(3));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(1, 1)),
                Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Right));
            Assert.That(_map.TryGet(new GridPos(1, 2), out _), Is.False);
            Assert.That(_map.TryGet(new GridPos(2, 2), out _), Is.False);
        }

        [Test]
        public void ImmediateDrag_WaitsForCellCenterBeforePlacingOrRetracing()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            stroke.BeginStroke(GridStrokeAction.Place, 1.1, 2.5, Direction.Right);
            stroke.ContinueStroke(2.1, 2.5, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(1));

            stroke.ContinueStroke(2.3, 2.5, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(2));

            stroke.ContinueStroke(1.9, 2.5, Direction.Left);
            Assert.That(_map.Count, Is.EqualTo(2));
            stroke.ContinueStroke(1.7, 2.5, Direction.Left);
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [Test]
        public void ImmediateDrag_KeepsDiagonalConnectedAfterReachingTheNextCenter()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            stroke.BeginStroke(GridStrokeAction.Place, 1.5, 1.5, Direction.Right);
            stroke.ContinueStroke(2.1, 2.1, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(1));
            stroke.ContinueStroke(2.5, 2.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(3));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(2, 1)),
                Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Up));

            stroke.ContinueStroke(1.5, 1.5, Direction.Down);
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [Test]
        public void ImmediateDrag_MergesCrossesAndRestoresInReverseOrder()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            var junction = new GridPos(4, 3);
            stroke.BeginStroke(GridStrokeAction.Place, 3.5, 3.5, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(1));
            stroke.ContinueStroke(5.5, 3.5, Direction.Right);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 4.5, 4.5, Direction.Down);
            stroke.ContinueStroke(4.5, 3.5, Direction.Down);
            Assert.That(_service.Conveyors.TryGetFlow(junction, out var merge), Is.True);
            Assert.That(merge.SecondaryInputSide, Is.EqualTo(Direction.Up));

            stroke.ContinueStroke(4.5, 2.5, Direction.Down);
            Assert.That(_service.Conveyors.GetCrossingFlow(junction), Is.EqualTo(ConveyorFlow.Straight(Direction.Down)));

            stroke.ContinueStroke(4.5, 3.5, Direction.Up);
            Assert.That(_service.Conveyors.GetCrossingFlow(junction), Is.Null);
            Assert.That(_map.TryGet(new GridPos(4, 2), out _), Is.False);
            Assert.That(_service.Conveyors.TryGetFlow(junction, out var restored), Is.True);
            Assert.That(restored, Is.EqualTo(merge));

            stroke.ContinueStroke(4.5, 4.5, Direction.Up);
            Assert.That(_service.Conveyors.GetConnections(junction),
                Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Right));
        }

        [Test]
        public void ImmediateDrag_ReversesEntryLinkAndDetachesTheOldExit()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            var junction = new GridPos(4, 3);
            stroke.BeginStroke(GridStrokeAction.Place, 4.5, 4.5, Direction.Down);
            stroke.ContinueStroke(4.5, 2.5, Direction.Down);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 3.5, 3.5, Direction.Right);
            stroke.ContinueStroke(4.5, 3.5, Direction.Right);
            stroke.ContinueStroke(4.5, 4.5, Direction.Up);
            Assert.That(_service.Conveyors.TryGetFlow(junction, out var corner), Is.True);
            Assert.That(corner, Is.EqualTo(new ConveyorFlow(Direction.Left, Direction.Up)));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(4, 2)), Is.EqualTo(ConveyorConnections.None));
            Assert.That(_service.Conveyors.TryGetFlow(new GridPos(4, 4), out var next), Is.True);
            Assert.That(next.InputSide, Is.EqualTo(Direction.Down));

            stroke.ContinueStroke(4.5, 3.5, Direction.Down);
            Assert.That(_service.Conveyors.GetConnections(new GridPos(4, 2)), Is.EqualTo(ConveyorConnections.Up));
        }

        [Test]
        public void ImmediateDrag_ObstacleEndsSegmentAndNextValidCellStartsANewOne()
        {
            var map = new GridPlacementMap(12, 8);
            var service = new GridPlacementService(map, new GameEvents(), new[] { GridTileIds.Conveyor, GridTileIds.Stack })
                { IsBuildAllowed = true };
            var stroke = new GridPlacementStroke(service, useImmediateDemoRules: true);
            Assert.That(service.TryPlace(new GridPos(3, 2), Direction.Up, GridTileIds.Stack), Is.EqualTo(PlacementCheck.Ok));
            stroke.BeginStroke(GridStrokeAction.Place, 1.5, 2.5, Direction.Right);
            stroke.ContinueStroke(5.5, 2.5, Direction.Right);
            Assert.That(service.Conveyors.GetConnections(new GridPos(2, 2)), Is.EqualTo(ConveyorConnections.Left));
            Assert.That(service.Conveyors.GetConnections(new GridPos(4, 2)), Is.EqualTo(ConveyorConnections.Right));
            Assert.That(stroke.LastPathPosition, Is.EqualTo(new GridPos(5, 2)));
        }

        [Test]
        public void ImmediateDrag_FollowsAnExistingRunThenExtendsWithoutAddingAnInlet()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            stroke.BeginStroke(GridStrokeAction.Place, 1.5, 2.5, Direction.Right);
            stroke.ContinueStroke(3.5, 2.5, Direction.Right);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 2.5, 2.5, Direction.Up);
            stroke.ContinueStroke(4.5, 2.5, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(4));
            Assert.That(_service.Conveyors.TryGetFlow(new GridPos(3, 2), out var flow), Is.True);
            Assert.That(flow, Is.EqualTo(ConveyorFlow.Straight(Direction.Right)));

            stroke.ContinueStroke(2.5, 2.5, Direction.Left);
            Assert.That(_map.Count, Is.EqualTo(3));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(3, 2)), Is.EqualTo(ConveyorConnections.Left));
        }

        [Test]
        public void ImmediateDrag_CrossingRejectsTurnsAndPreservesBothLanes()
        {
            var stroke = new GridPlacementStroke(_service, useImmediateDemoRules: true);
            var junction = new GridPos(4, 3);
            stroke.BeginStroke(GridStrokeAction.Place, 3.5, 3.5, Direction.Right);
            stroke.ContinueStroke(5.5, 3.5, Direction.Right);
            stroke.EndStroke();
            stroke.BeginStroke(GridStrokeAction.Place, 4.5, 4.5, Direction.Down);
            stroke.ContinueStroke(4.5, 2.5, Direction.Down);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 4.5, 4.5, Direction.Down);
            stroke.ContinueStroke(4.5, 3.5, Direction.Down);
            stroke.ContinueStroke(5.5, 3.5, Direction.Right);
            Assert.That(stroke.LastResult, Is.EqualTo(PlacementCheck.InvalidConnection));
            Assert.That(stroke.LastPathPosition, Is.Null);
            Assert.That(_service.Conveyors.GetCrossingFlow(junction), Is.EqualTo(ConveyorFlow.Straight(Direction.Down)));
            Assert.That(_service.Conveyors.GetConnections(junction).Count(), Is.EqualTo(4));

            stroke.ContinueStroke(6.5, 3.5, Direction.Right);
            Assert.That(stroke.LastPathPosition, Is.EqualTo(new GridPos(6, 3)));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(6, 3)), Is.EqualTo(ConveyorConnections.None));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DragOverExistingBelt_ConnectsOnlyWhenReleasedOnIt(bool finishOnBelt)
        {
            var service = new GridPlacementService(_map, new GameEvents(), new[] { GridTileIds.Conveyor },
                allowConveyorMerge: true) { IsBuildAllowed = true };
            var stroke = new GridPlacementStroke(service, connectExistingOnlyAtEndpoints: true);
            var junction = new GridPos(4, 3);
            var original = ConveyorConnections.Left | ConveyorConnections.Right;
            stroke.BeginStroke(GridStrokeAction.Place, 3.5, 3.5, Direction.Right);
            stroke.ContinueStroke(5.5, 3.5, Direction.Right);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 4.5, 5.5, Direction.Down);
            stroke.ContinueStroke(4.5, 3.5, Direction.Down);
            Assert.That(service.Conveyors.GetConnections(junction), Is.EqualTo(original));
            if (!finishOnBelt) stroke.ContinueStroke(4.5, 1.5, Direction.Down);
            stroke.ConnectDragEndpoint(finishOnBelt ? junction : new GridPos(4, 1));
            stroke.EndStroke();

            Assert.That(service.Conveyors.GetConnections(junction),
                Is.EqualTo(finishOnBelt ? original | ConveyorConnections.Up : original));
            Assert.That(service.Conveyors.TryGetFlow(junction, out ConveyorFlow flow), Is.True);
            Assert.That(flow.OutputSide, Is.EqualTo(Direction.Right));
            if (!finishOnBelt)
            {
                Assert.That(service.Conveyors.GetConnections(new GridPos(4, 4)), Is.EqualTo(ConveyorConnections.Up));
                Assert.That(service.Conveyors.GetConnections(new GridPos(4, 2)), Is.EqualTo(ConveyorConnections.Down));
            }
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(false, false, true)]
        public void DragFromOneStraightRunToAnother_JoinsBothEnds(bool targetFacesDrag, bool releaseBeforeTarget,
            bool followTarget)
        {
            var stroke = new GridPlacementStroke(_service, connectExistingOnlyAtEndpoints: true);
            stroke.BeginStroke(GridStrokeAction.Place, 1.5, 3.5, Direction.Right);
            stroke.ContinueStroke(2.5, 3.5, Direction.Right);
            stroke.EndStroke();
            Direction targetFacing = targetFacesDrag ? Direction.Left : Direction.Right;
            stroke.BeginStroke(GridStrokeAction.Place, targetFacesDrag ? 7.5 : 5.5, 3.5, targetFacing);
            stroke.ContinueStroke(targetFacesDrag ? 5.5 : 7.5, 3.5, targetFacing);
            stroke.EndStroke();

            stroke.BeginStroke(GridStrokeAction.Place, 2.5, 3.5, Direction.Right);
            int releaseX = followTarget ? 7 : releaseBeforeTarget ? 4 : 5;
            stroke.ContinueStroke(releaseX + 0.5, 3.5, Direction.Right);
            Assert.That(stroke.TryPreviewDragConnection(new GridPos(releaseX, 3), out var source, out var target), Is.True);
            Assert.That(source.Position, Is.EqualTo(new GridPos(4, 3)));
            Assert.That(target.Position, Is.EqualTo(new GridPos(5, 3)));
            Assert.That(_service.Conveyors.GetConnections(source.Position), Is.EqualTo(ConveyorConnections.Left));
            Assert.That(stroke.ConnectDragEndpoint(new GridPos(releaseX, 3)), Is.EqualTo(PlacementCheck.Ok));
            for (int x = 2; x <= 6; x++)
            {
                var cell = new GridPos(x, 3);
                Assert.That(_service.Conveyors.GetConnections(cell),
                    Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Right));
                Assert.That(_service.Conveyors.TryGetFlow(cell, out ConveyorFlow flow), Is.True);
                Assert.That(flow.OutputSide, Is.EqualTo(Direction.Right));
            }
        }

        [Test]
        public void DragIntoIsolatedBelt_CanJoinFromItsFormerOutlet()
        {
            var target = new GridPos(4, 3);
            _service.TryPlace(target, Direction.Right);
            var stroke = new GridPlacementStroke(_service, connectExistingOnlyAtEndpoints: true);
            stroke.BeginStroke(GridStrokeAction.Place, 6.5, 3.5, Direction.Left);
            stroke.ContinueStroke(4.5, 3.5, Direction.Left);

            Assert.That(stroke.ConnectDragEndpoint(target), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_service.Conveyors.GetConnections(target), Is.EqualTo(ConveyorConnections.Right));
            Assert.That(_service.Conveyors.TryGetFlow(target, out ConveyorFlow flow), Is.True);
            Assert.That(flow.OutputSide, Is.EqualTo(Direction.Left));
        }

        [Test]
        public void DragFromExistingEndpoint_ExtendsOnlyTheDrawnPath()
        {
            var stroke = new GridPlacementStroke(_service, connectExistingOnlyAtEndpoints: true);
            stroke.BeginStroke(GridStrokeAction.Place, 2.5, 2.5, Direction.Right);
            stroke.ContinueStroke(3.5, 2.5, Direction.Right);
            stroke.EndStroke();
            stroke.BeginStroke(GridStrokeAction.Place, 3.5, 2.5, Direction.Up);
            stroke.ContinueStroke(3.5, 4.5, Direction.Up);
            stroke.ConnectDragEndpoint(new GridPos(3, 4));
            stroke.EndStroke();

            Assert.That(_map.Count, Is.EqualTo(4));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(3, 2)),
                Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Up));
        }

        [Test]
        public void FastHorizontalMove_FillsEveryCrossedCell()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.1, 2.4, Direction.Up);
            _stroke.ContinueStroke(10.9, 2.4, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(11));
            for (int x = 0; x <= 10; x++) AssertOccupied(x, 2);
        }

        [Test]
        public void FastVerticalMove_FillsEveryCrossedCell()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 2.1, 0.1, Direction.Up);
            _stroke.ContinueStroke(2.1, 7.9, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(8));
            for (int y = 0; y < 8; y++) AssertOccupied(2, y);
        }

        [Test]
        public void ExactCornerCrossing_KeepsConveyorPathCardinal()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.ContinueStroke(7.5, 7.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(15));
            for (int value = 0; value < 8; value++) AssertOccupied(value, value);
        }

        [Test]
        public void FractionalPointerPath_PaintsCellsCrossedBetweenCenters()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.1, 0.2, Direction.Up);
            _stroke.ContinueStroke(3.9, 1.6, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(5));
            AssertOccupied(0, 0);
            AssertOccupied(1, 0);
            AssertOccupied(2, 0);
            AssertOccupied(2, 1);
            AssertOccupied(3, 1);
        }

        [Test]
        public void ReverseMove_FromExactGridBoundary_VisitsEachCellOnce()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 5d, 3d, Direction.Left);
            _stroke.ContinueStroke(1d, 3d, Direction.Left);
            Assert.That(_map.Count, Is.EqualTo(5));
            for (int x = 1; x <= 5; x++) AssertOccupied(x, 3);
        }

        [Test]
        public void LargeOutsideCoordinates_AreClippedToMap()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, -1000000d, 2.5, Direction.Up);
            _stroke.ContinueStroke(1000000d, 2.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(12));
            Assert.That(_stroke.AttemptedCount, Is.EqualTo(12));
        }

        [TestCase(12d, 0.5, 12d, 7.5)]
        [TestCase(0.5, 8d, 11.5, 8d)]
        [TestCase(-2d, -2d, -1d, 9d)]
        public void OutsideSegments_DoNotPaintBoundaryOrUnrelatedCells(double startX, double startY, double endX, double endY)
        {
            _stroke.BeginStroke(GridStrokeAction.Place, startX, startY, Direction.Up);
            _stroke.ContinueStroke(endX, endY, Direction.Up);
            Assert.That(_map.Count, Is.Zero);
        }

        [Test]
        public void RevisitedCells_AreNotRetriedAfterExternalRemoval()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.ContinueStroke(5.5, 0.5, Direction.Up);
            _service.TryRemove(new GridPos(2, 0));
            _stroke.ContinueStroke(0.5, 0.5, Direction.Down);
            Assert.That(_stroke.AttemptedCount, Is.EqualTo(6));
            Assert.That(_map.TryGet(new GridPos(2, 0), out _), Is.False);
            _map.TryGet(new GridPos(1, 0), out GridPlacement placement);
            Assert.That(placement.Facing, Is.EqualTo(Direction.Right));
        }

        [Test]
        public void SecondButton_DoesNotChangeFirstAction()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 1.5, Direction.Up);
            Assert.That(_stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 1.5, Direction.Up), Is.False);
            _stroke.ContinueStroke(5.5, 1.5, Direction.Up);
            Assert.That(_stroke.Action, Is.EqualTo(GridStrokeAction.Place));
            Assert.That(_map.Count, Is.EqualTo(6));
        }

        [Test]
        public void MixedOccupiedCells_DoNotTurnPlacementIntoRemoval()
        {
            _service.TryPlace(new GridPos(2, 2), Direction.Down);
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 2.5, Direction.Right);
            _stroke.ContinueStroke(5.5, 2.5, Direction.Right);
            Assert.That(_map.Count, Is.EqualTo(6));
            _map.TryGet(new GridPos(2, 2), out GridPlacement placement);
            Assert.That(placement.Facing, Is.EqualTo(Direction.Down));
        }

        [Test]
        public void RemoveStroke_RemovesOccupiedCellsAndSkipsEmptyCells()
        {
            _service.TryPlace(new GridPos(1, 1), Direction.Up);
            _service.TryPlace(new GridPos(4, 1), Direction.Up);
            _stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 1.5, Direction.Up);
            _stroke.ContinueStroke(5.5, 1.5, Direction.Up);
            Assert.That(_map.Count, Is.Zero);
            Assert.That(_stroke.AttemptedCount, Is.EqualTo(6));
        }

        [Test]
        public void ChangedFacing_OnlyAffectsNewlyVisitedCells()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.ContinueStroke(2.5, 0.5, Direction.Right);
            _map.TryGet(new GridPos(0, 0), out GridPlacement original);
            _map.TryGet(new GridPos(1, 0), out GridPlacement added);
            Assert.That(original.Facing, Is.EqualTo(Direction.Up));
            Assert.That(added.Facing, Is.EqualTo(Direction.Right));
        }

        [Test]
        public void BreakSegment_DoesNotConnectAcrossViewportExit()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.BreakSegment();
            _stroke.ContinueStroke(10.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(2));
            AssertOccupied(0, 0);
            AssertOccupied(10, 0);
        }

        [Test]
        public void EndStroke_StopsMovementAndNewStrokeCanRevisitCells()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.EndStroke();
            Assert.That(_stroke.ContinueStroke(5.5, 0.5, Direction.Up), Is.Zero);
            Assert.That(_map.Count, Is.EqualTo(1));
            Assert.That(_stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 0.5, Direction.Up), Is.True);
            Assert.That(_map.Count, Is.Zero);
        }

        [Test]
        public void NonFinitePoint_BreaksContinuityAndDoesNotChangeMap()
        {
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.ContinueStroke(double.NaN, double.PositiveInfinity, Direction.Up);
            _stroke.ContinueStroke(10.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(2));
        }

        [Test]
        public void BuildLock_PreventsStrokeMutations()
        {
            _service.IsBuildAllowed = false;
            _stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up);
            _stroke.ContinueStroke(5.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.Zero);
            Assert.That(_stroke.LastResult, Is.EqualTo(PlacementCheck.NotBuildPhase));
        }

        private void AssertOccupied(int x, int y)
            => Assert.That(_map.TryGet(new GridPos(x, y), out _), Is.True, new GridPos(x, y).ToString());
    }
}
