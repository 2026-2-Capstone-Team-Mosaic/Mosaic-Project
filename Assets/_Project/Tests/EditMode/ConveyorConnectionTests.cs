using System;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class ConveyorConnectionTests
    {
        private GridPlacementMap _map;
        private GameEvents _events;
        private GridPlacementService _service;
        private ConveyorConnectionService _conveyors;

        [SetUp]
        public void SetUp()
        {
            _map = new GridPlacementMap(8, 8);
            _events = new GameEvents();
            _service = new GridPlacementService(_map, _events, new[] { GridTileIds.Stack, GridTileIds.Conveyor }) { IsBuildAllowed = true };
            _conveyors = _service.Conveyors;
        }

        [TestCase(ConveyorConnections.None, ConveyorShape.End, Direction.Left)]
        [TestCase(ConveyorConnections.Up, ConveyorShape.End, Direction.Up)]
        [TestCase(ConveyorConnections.Right, ConveyorShape.End, Direction.Right)]
        [TestCase(ConveyorConnections.Down, ConveyorShape.End, Direction.Down)]
        [TestCase(ConveyorConnections.Left, ConveyorShape.End, Direction.Left)]
        [TestCase(ConveyorConnections.Up | ConveyorConnections.Down, ConveyorShape.Straight, Direction.Up)]
        [TestCase(ConveyorConnections.Left | ConveyorConnections.Right, ConveyorShape.Straight, Direction.Right)]
        [TestCase(ConveyorConnections.Up | ConveyorConnections.Right, ConveyorShape.Curve, Direction.Up)]
        [TestCase(ConveyorConnections.Right | ConveyorConnections.Down, ConveyorShape.Curve, Direction.Right)]
        [TestCase(ConveyorConnections.Down | ConveyorConnections.Left, ConveyorShape.Curve, Direction.Down)]
        [TestCase(ConveyorConnections.Left | ConveyorConnections.Up, ConveyorShape.Curve, Direction.Left)]
        public void EveryValidMask_ResolvesShapeAndFacing(ConveyorConnections mask, ConveyorShape shape, Direction facing)
        {
            Assert.That(mask.GetShape(), Is.EqualTo(shape));
            Assert.That(mask.GetFacing(Direction.Left), Is.EqualTo(facing));
        }

        [Test]
        public void Placement_ConnectsBothEndsAndConvertsCorner()
        {
            Place(2, 2);
            Place(3, 2);
            Place(3, 3);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Right));
            Assert.That(Get(3, 2), Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Up));
            Assert.That(Get(3, 3), Is.EqualTo(ConveyorConnections.Down));
            AssertInvariants();
        }

        [Test]
        public void FullBelt_DoesNotGiveExistingConnectionsToNewNeighbor()
        {
            Place(1, 2);
            Place(2, 2);
            Place(3, 2);
            Place(2, 3);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Right));
            Assert.That(Get(2, 3), Is.EqualTo(ConveyorConnections.None));
            AssertInvariants();
        }

        [Test]
        public void MultipleCandidates_SelectTwoOldestEvenWhenTheyBend()
        {
            Place(2, 1);
            Place(3, 2);
            Place(2, 3);
            Place(1, 2);
            Place(2, 2);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Down | ConveyorConnections.Right));
            Assert.That(Get(1, 2), Is.EqualTo(ConveyorConnections.None));
            Assert.That(Get(2, 3), Is.EqualTo(ConveyorConnections.None));
            AssertInvariants();
        }

        [Test]
        public void Endpoint_KeepsOldConnectionAndFillsOneFreeSlot()
        {
            Place(1, 2);
            Place(2, 2);
            Place(2, 3);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Up));
            Assert.That(Get(1, 2), Is.EqualTo(ConveyorConnections.Right));
        }

        [Test]
        public void Remove_FreesBothEndsWithoutConnectingWaitingNeighbor()
        {
            Place(1, 2);
            Place(3, 2);
            Place(2, 2);
            Place(2, 3);
            _service.TryRemove(new GridPos(3, 2));
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Left));
            Assert.That(Get(2, 3), Is.EqualTo(ConveyorConnections.None));
            Assert.That(Get(3, 2), Is.EqualTo(ConveyorConnections.None));
            AssertInvariants();
        }

        [Test]
        public void RemoveMiddle_ReturnsNeighborsToIsolatedEnds()
        {
            Place(1, 2);
            Place(2, 2);
            Place(3, 2);
            _service.TryRemove(new GridPos(2, 2));
            Assert.That(Get(1, 2), Is.EqualTo(ConveyorConnections.None));
            Assert.That(Get(3, 2), Is.EqualTo(ConveyorConnections.None));
            _service.TryPlace(new GridPos(2, 2), Direction.Up, GridTileIds.Stack);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.None));
            AssertInvariants();
        }

        [Test]
        public void OtherTileKinds_DoNotConnect()
        {
            _service.TryPlace(new GridPos(1, 2), Direction.Up, GridTileIds.Stack);
            Place(2, 2);
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.None));
        }

        [Test]
        public void Prediction_DoesNotChangeStateAndMatchesActualPlacement()
        {
            Place(2, 1);
            Place(3, 2);
            Place(2, 3);
            ConveyorConnections predicted = _conveyors.PredictConnections(new GridPos(2, 2));
            Assert.That(_map.Count, Is.EqualTo(3));
            Assert.That(Get(2, 1), Is.EqualTo(ConveyorConnections.None));
            Assert.That(Get(3, 2), Is.EqualTo(ConveyorConnections.None));
            Place(2, 2);
            Assert.That(Get(2, 2), Is.EqualTo(predicted));
            AssertInvariants();
        }

        [Test]
        public void Rotate_ChangesFallbackWithoutBreakingConnections()
        {
            Place(1, 2);
            Place(2, 2);
            _service.TryRotate(new GridPos(2, 2));
            Assert.That(Get(2, 2), Is.EqualTo(ConveyorConnections.Left));
            AssertInvariants();
        }

        [Test]
        public void Notifications_ObserveCompletedSymmetricState()
        {
            int notifications = 0;
            _events.OnConveyorConnectionsChanged += position => { notifications++; AssertInvariants(); };
            _events.OnGridObjectPlaced += placement => AssertInvariants();
            _events.OnGridObjectRemoved += position => AssertInvariants();
            Place(1, 2);
            Place(2, 2);
            _service.TryRemove(new GridPos(1, 2));
            Assert.That(notifications, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void Drag_ConnectsInterpolatedCellsAcrossBend()
        {
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, 1.5, 1.5, Direction.Up, GridTileIds.Conveyor);
            stroke.ContinueStroke(5.5, 1.5, Direction.Up);
            stroke.ContinueStroke(5.5, 5.5, Direction.Up);
            stroke.EndStroke();
            Assert.That(Get(3, 1).GetShape(), Is.EqualTo(ConveyorShape.Straight));
            Assert.That(Get(5, 1), Is.EqualTo(ConveyorConnections.Left | ConveyorConnections.Up));
            Assert.That(Get(5, 5).GetShape(), Is.EqualTo(ConveyorShape.End));
            AssertInvariants();
        }

        [Test]
        public void SeededEdits_PreserveConnectionsAndNeverCreateOneSidedOrExcessLinks()
        {
            var random = new Random(1741);
            var previous = new ConveyorConnections[_map.Capacity];
            for (int step = 0; step < 1000; step++)
            {
                for (int index = 0; index < previous.Length; index++)
                    previous[index] = _conveyors.GetConnections(new GridPos(index % _map.Width, index / _map.Width));
                var position = new GridPos(random.Next(_map.Width), random.Next(_map.Height));
                if (_map.TryGet(position, out _)) _service.TryRemove(position);
                else
                {
                    _service.TryPlace(position, Direction.Up, GridTileIds.Conveyor);
                    for (int index = 0; index < previous.Length; index++)
                    {
                        var mask = _conveyors.GetConnections(new GridPos(index % _map.Width, index / _map.Width));
                        Assert.That(mask & previous[index], Is.EqualTo(previous[index]), "새 배치가 기존 연결을 제거했습니다.");
                    }
                }
                AssertInvariants();
            }
        }

        private void Place(int x, int y)
            => Assert.That(_service.TryPlace(new GridPos(x, y), Direction.Up, GridTileIds.Conveyor), Is.EqualTo(PlacementCheck.Ok));

        private ConveyorConnections Get(int x, int y) => _conveyors.GetConnections(new GridPos(x, y));

        private void AssertInvariants()
        {
            for (int y = 0; y < _map.Height; y++)
                for (int x = 0; x < _map.Width; x++)
                {
                    var position = new GridPos(x, y);
                    ConveyorConnections mask = _conveyors.GetConnections(position);
                    Assert.That(mask.Count(), Is.LessThanOrEqualTo(ConveyorConnectionRules.MaxConnections));
                    if (!_map.TryGet(position, out GridPlacement placement) || placement.TileId != GridTileIds.Conveyor)
                        Assert.That(mask, Is.EqualTo(ConveyorConnections.None));
                    for (int side = 0; side < 4; side++)
                    {
                        var direction = (Direction)side;
                        if ((mask & direction.ToConnection()) == 0) continue;
                        GridPos neighbor = position + direction.ToOffset();
                        Assert.That(_map.TryGet(neighbor, out GridPlacement other), Is.True);
                        Assert.That(other.TileId, Is.EqualTo(GridTileIds.Conveyor));
                        Assert.That(_conveyors.GetConnections(neighbor) & direction.Opposite().ToConnection(), Is.Not.EqualTo(ConveyorConnections.None));
                    }
                }
        }
    }
}
