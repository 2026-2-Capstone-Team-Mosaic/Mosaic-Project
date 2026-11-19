using System;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class GridPlacementServiceTests
    {
        private GridPlacementMap _map;
        private GameEvents _events;
        private GridPlacementService _service;

        [SetUp]
        public void SetUp()
        {
            _map = new GridPlacementMap(4, 3);
            _events = new GameEvents();
            _service = new GridPlacementService(_map, _events) { IsBuildAllowed = true };
        }

        [TestCase(0, 0)]
        [TestCase(3, 2)]
        public void EmptyCell_CanBePlaced(int x, int y)
        {
            var position = new GridPos(x, y);
            Assert.That(_service.TryPlace(position, Direction.Right), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_map.TryGet(position, out GridPlacement placement), Is.True);
            Assert.That(placement.Position, Is.EqualTo(position));
            Assert.That(placement.Facing, Is.EqualTo(Direction.Right));
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [Test]
        public void OccupiedCell_RejectsDuplicateWithoutReplacingOriginal()
        {
            var position = new GridPos(1, 1);
            _service.TryPlace(position, Direction.Up);
            Assert.That(_service.TryPlace(position, Direction.Down), Is.EqualTo(PlacementCheck.Occupied));
            Assert.That(_map.TryGet(position, out GridPlacement placement), Is.True);
            Assert.That(placement.Facing, Is.EqualTo(Direction.Up));
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(4, 0)]
        [TestCase(0, 3)]
        public void OutsideCell_RejectsPlaceAndRemove(int x, int y)
        {
            var position = new GridPos(x, y);
            Assert.That(_service.TryPlace(position, Direction.Up), Is.EqualTo(PlacementCheck.OutOfBounds));
            Assert.That(_service.TryRemove(position), Is.EqualTo(PlacementCheck.OutOfBounds));
            Assert.That(_map.TryGet(position, out _), Is.False);
            Assert.That(_map.Count, Is.Zero);
        }

        [Test]
        public void RemovedCell_CanBePlacedAgainWithDifferentDirection()
        {
            var position = new GridPos(2, 1);
            _service.TryPlace(position, Direction.Up);
            Assert.That(_service.TryRemove(position), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_map.TryGet(position, out _), Is.False);
            Assert.That(_map.Count, Is.Zero);
            Assert.That(_service.TryPlace(position, Direction.Left), Is.EqualTo(PlacementCheck.Ok));
        }

        [Test]
        public void EmptyCell_RemoveIsSafeAndDoesNotPublish()
        {
            int removedCount = 0;
            _events.OnGridObjectRemoved += position => removedCount++;
            Assert.That(_service.TryRemove(new GridPos(0, 0)), Is.EqualTo(PlacementCheck.Empty));
            Assert.That(_map.Count, Is.Zero);
            Assert.That(removedCount, Is.Zero);
        }

        [Test]
        public void BuildDisabled_RejectsBothCommandsAndKeepsOccupancy()
        {
            var position = new GridPos(1, 1);
            _service.TryPlace(position, Direction.Up);
            _service.IsBuildAllowed = false;
            Assert.That(_service.TryPlace(new GridPos(0, 0), Direction.Up), Is.EqualTo(PlacementCheck.NotBuildPhase));
            Assert.That(_service.TryRemove(position), Is.EqualTo(PlacementCheck.NotBuildPhase));
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [Test]
        public void Events_ArePublishedOnceAfterStateChanges()
        {
            var position = new GridPos(1, 1);
            int placedCount = 0;
            int removedCount = 0;
            _events.OnGridObjectPlaced += placement =>
            {
                placedCount++;
                Assert.That(placement.Position, Is.EqualTo(position));
                Assert.That(_map.TryGet(position, out _), Is.True);
            };
            _events.OnGridObjectRemoved += removed =>
            {
                removedCount++;
                Assert.That(removed, Is.EqualTo(position));
                Assert.That(_map.TryGet(position, out _), Is.False);
            };
            _service.TryPlace(position, Direction.Up);
            _service.TryPlace(position, Direction.Up);
            _service.TryRemove(position);
            _service.TryRemove(position);
            Assert.That(placedCount, Is.EqualTo(1));
            Assert.That(removedCount, Is.EqualTo(1));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void InvalidDirection_RejectsPlacement(int facing)
        {
            Assert.That(_service.TryPlace(new GridPos(0, 0), (Direction)facing), Is.EqualTo(PlacementCheck.InvalidDirection));
            Assert.That(_map.Count, Is.Zero);
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(-1, 1)]
        public void InvalidMapSize_IsRejected(int width, int height)
            => Assert.Throws<ArgumentOutOfRangeException>(() => new GridPlacementMap(width, height));

        [Test]
        public void FullMap_PreservesEveryCellAndDirection()
        {
            for (int y = 0; y < _map.Height; y++)
                for (int x = 0; x < _map.Width; x++)
                    Assert.That(_service.TryPlace(new GridPos(x, y), (Direction)((x + y) % 4)), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_map.Count, Is.EqualTo(_map.Capacity));
            for (int y = 0; y < _map.Height; y++)
                for (int x = 0; x < _map.Width; x++)
                {
                    Assert.That(_map.TryGet(new GridPos(x, y), out GridPlacement placement), Is.True);
                    Assert.That(placement.Facing, Is.EqualTo((Direction)((x + y) % 4)));
                }
        }

        [Test]
        public void Rotate_PreservesOccupancyAndPublishesUpdatedDirection()
        {
            var position = new GridPos(1, 1);
            _service.TryPlace(position, Direction.Left);
            int rotations = 0;
            _events.OnGridObjectRotated += placement =>
            {
                rotations++;
                Assert.That(placement.Facing, Is.EqualTo(Direction.Up));
                Assert.That(_map.TryGet(position, out GridPlacement actual), Is.True);
                Assert.That(actual.Facing, Is.EqualTo(placement.Facing));
            };
            Assert.That(_service.TryRotate(position), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_map.Count, Is.EqualTo(1));
            Assert.That(rotations, Is.EqualTo(1));
        }

        [Test]
        public void CounterClockwiseRotation_WrapsToLeft()
        {
            var position = new GridPos(1, 1);
            _service.TryPlace(position, Direction.Up);
            Assert.That(_service.TryRotate(position, false), Is.EqualTo(PlacementCheck.Ok));
            _map.TryGet(position, out GridPlacement actual);
            Assert.That(actual.Facing, Is.EqualTo(Direction.Left));
        }

        [Test]
        public void Rotate_RejectsEmptyOutsideAndLockedWithoutPublishing()
        {
            int rotations = 0;
            _events.OnGridObjectRotated += placement => rotations++;
            Assert.That(_service.TryRotate(new GridPos(1, 1)), Is.EqualTo(PlacementCheck.Empty));
            Assert.That(_service.TryRotate(new GridPos(-1, 1)), Is.EqualTo(PlacementCheck.OutOfBounds));
            _service.TryPlace(new GridPos(1, 1), Direction.Up);
            _service.IsBuildAllowed = false;
            Assert.That(_service.TryRotate(new GridPos(1, 1)), Is.EqualTo(PlacementCheck.NotBuildPhase));
            Assert.That(rotations, Is.Zero);
        }
    }
}
