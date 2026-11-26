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
