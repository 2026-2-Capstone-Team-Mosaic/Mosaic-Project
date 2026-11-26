using System;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class GridTilePlacementTests
    {
        private GridPlacementMap _map;
        private GridPlacementService _service;

        [SetUp]
        public void SetUp()
        {
            _map = new GridPlacementMap(8, 4);
            _service = new GridPlacementService(_map, new GameEvents(), new[] { GridTileIds.Conveyor, GridTileIds.Stack, GridTileIds.Queue })
                { IsBuildAllowed = true };
        }

        [Test]
        public void MixedTypes_StoreIndependentKinds()
        {
            string[] ids = { GridTileIds.Conveyor, GridTileIds.Stack, GridTileIds.Queue };
            for (int index = 0; index < ids.Length; index++)
            {
                var position = new GridPos(index, 0);
                Assert.That(_service.TryPlace(position, Direction.Right, ids[index]), Is.EqualTo(PlacementCheck.Ok));
                Assert.That(_map.TryGet(position, out GridPlacement placement), Is.True);
                Assert.That(placement.TileId, Is.EqualTo(ids[index]));
            }
            Assert.That(_map.Count, Is.EqualTo(3));
        }

        [TestCase(GridTileIds.Stack)]
        [TestCase(GridTileIds.Queue)]
        public void Rotate_PreservesKindAndCount(string tileId)
        {
            var position = new GridPos(1, 1);
            _service.TryPlace(position, Direction.Up, tileId);
            _service.TryRotate(position);
            _map.TryGet(position, out GridPlacement placement);
            Assert.That(placement.TileId, Is.EqualTo(tileId));
            Assert.That(placement.Facing, Is.EqualTo(Direction.Right));
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("unknown")]
        public void UnknownKind_IsRejected(string tileId)
        {
            Assert.That(_service.TryPlace(new GridPos(0, 0), Direction.Up, tileId), Is.EqualTo(PlacementCheck.InvalidTileType));
            Assert.That(_map.Count, Is.Zero);
        }

        [Test]
        public void RemoveAndReplace_CanChangeKind()
        {
            var position = new GridPos(0, 0);
            _service.TryPlace(position, Direction.Up, GridTileIds.Stack);
            _service.TryRemove(position);
            _service.TryPlace(position, Direction.Up, GridTileIds.Queue);
            _map.TryGet(position, out GridPlacement placement);
            Assert.That(placement.TileId, Is.EqualTo(GridTileIds.Queue));
            Assert.That(_map.Count, Is.EqualTo(1));
        }

        [Test]
        public void Stroke_LatchesKindUntilReleased()
        {
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up, GridTileIds.Conveyor);
            Assert.That(stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up, GridTileIds.Queue), Is.False);
            stroke.ContinueStroke(6.5, 0.5, Direction.Right);
            for (int x = 0; x <= 6; x++)
            {
                _map.TryGet(new GridPos(x, 0), out GridPlacement placement);
                Assert.That(placement.TileId, Is.EqualTo(GridTileIds.Conveyor));
            }
            stroke.EndStroke();
            stroke.BeginStroke(GridStrokeAction.Place, 0.5, 1.5, Direction.Up, GridTileIds.Queue);
            _map.TryGet(new GridPos(0, 1), out GridPlacement newer);
            Assert.That(newer.TileId, Is.EqualTo(GridTileIds.Queue));
        }

        [Test]
        public void LegacyCalls_UseConfiguredDefaultKind()
        {
            var service = new GridPlacementService(_map, new GameEvents(), new[] { GridTileIds.Queue }) { IsBuildAllowed = true };
            Assert.That(service.TryPlace(new GridPos(0, 0), Direction.Up), Is.EqualTo(PlacementCheck.Ok));
            _map.TryGet(new GridPos(0, 0), out GridPlacement placement);
            Assert.That(placement.TileId, Is.EqualTo(GridTileIds.Queue));
        }

        [Test]
        public void InvalidCatalog_IsRejected()
        {
            Assert.Throws<ArgumentException>(() => new GridPlacementService(_map, new GameEvents(), new string[0]));
            Assert.Throws<ArgumentException>(() => new GridPlacementService(_map, new GameEvents(), new[] { "" }));
            Assert.Throws<ArgumentException>(() => new GridPlacementService(_map, new GameEvents(), new[] { "box", "box" }));
        }

        [TestCase(GridTileIds.Stack)]
        [TestCase(GridTileIds.Queue)]
        public void NonConveyorHold_PlacesOnlyInitialCell(string tileId)
        {
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up, tileId);
            stroke.ContinueStroke(7.5, 0.5, Direction.Right);
            stroke.BreakSegment();
            stroke.ContinueStroke(5.5, 2.5, Direction.Down);
            Assert.That(stroke.CanDragPlace, Is.False);
            Assert.That(_map.Count, Is.EqualTo(1));
            Assert.That(stroke.AttemptedCount, Is.EqualTo(1));
            stroke.EndStroke();
            stroke.BeginStroke(GridStrokeAction.Place, 7.5, 0.5, Direction.Up, tileId);
            Assert.That(_map.Count, Is.EqualTo(2));
        }

        [TestCase(GridTileIds.Stack)]
        [TestCase(GridTileIds.Queue)]
        public void NonConveyorHold_FromOutsideDoesNotPlaceOnEntry(string tileId)
        {
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, -1.5, 0.5, Direction.Up, tileId);
            stroke.ContinueStroke(3.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.Zero);
            Assert.That(stroke.LastResult, Is.EqualTo(PlacementCheck.OutOfBounds));
        }

        [TestCase(GridTileIds.Stack)]
        [TestCase(GridTileIds.Queue)]
        public void NonConveyorHold_BlockedClickDoesNotPlaceLater(string tileId)
        {
            _service.TryPlace(new GridPos(0, 0), Direction.Up, tileId);
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, 0.5, 0.5, Direction.Up, tileId);
            stroke.ContinueStroke(3.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.EqualTo(1));
            Assert.That(stroke.LastResult, Is.EqualTo(PlacementCheck.Occupied));
        }

        [Test]
        public void RemoveDrag_StillRemovesAllThreeKinds()
        {
            string[] ids = { GridTileIds.Conveyor, GridTileIds.Stack, GridTileIds.Queue };
            for (int index = 0; index < ids.Length; index++) _service.TryPlace(new GridPos(index, 0), Direction.Up, ids[index]);
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Remove, 0.5, 0.5, Direction.Up);
            stroke.ContinueStroke(2.5, 0.5, Direction.Up);
            Assert.That(_map.Count, Is.Zero);
        }
    }
}
