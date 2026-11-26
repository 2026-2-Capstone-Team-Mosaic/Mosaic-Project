using System;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public sealed class ConveyorFlowTests
    {
        private GridPlacementMap _map;
        private GridPlacementService _service;

        [SetUp]
        public void SetUp()
        {
            _map = new GridPlacementMap(10, 10);
            _service = new GridPlacementService(_map, new GameEvents(), new[] { GridTileIds.Stack, GridTileIds.Conveyor }) { IsBuildAllowed = true };
        }

        [Test]
        public void Ports_ReportExactlyOneInputAndOutput()
        {
            var flow = new ConveyorFlow(Direction.Left, Direction.Up);
            Assert.That(flow.GetPort(Direction.Left), Is.EqualTo(ConveyorPortState.In));
            Assert.That(flow.GetPort(Direction.Up), Is.EqualTo(ConveyorPortState.Out));
            Assert.That(flow.GetPort(Direction.Right), Is.EqualTo(ConveyorPortState.None));
            Assert.That(flow.GetPort(Direction.Down), Is.EqualTo(ConveyorPortState.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ConveyorFlow(Direction.Up, Direction.Up));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ConveyorFlow((Direction)7, Direction.Up));
        }

        [TestCase(Direction.Up)]
        [TestCase(Direction.Right)]
        [TestCase(Direction.Down)]
        [TestCase(Direction.Left)]
        public void Drag_OverridesInitialFacingAndFollowsAllFourDirections(Direction direction)
        {
            var start = new GridPos(4, 4);
            GridPos offset = direction.ToOffset();
            Stroke(start, new GridPos(4 + offset.X * 2, 4 + offset.Y * 2));
            for (int step = 0; step <= 2; step++)
            {
                ConveyorFlow flow = Flow(new GridPos(4 + offset.X * step, 4 + offset.Y * step));
                Assert.That(flow.InputSide, Is.EqualTo(direction.Opposite()));
                Assert.That(flow.OutputSide, Is.EqualTo(direction));
            }
            AssertFlowInvariants();
        }

        [TestCase(Direction.Left, Direction.Up)]
        [TestCase(Direction.Up, Direction.Left)]
        [TestCase(Direction.Up, Direction.Right)]
        [TestCase(Direction.Right, Direction.Up)]
        [TestCase(Direction.Right, Direction.Down)]
        [TestCase(Direction.Down, Direction.Right)]
        [TestCase(Direction.Down, Direction.Left)]
        [TestCase(Direction.Left, Direction.Down)]
        public void Corner_KeepsArrivalSideAndChangesExitToNextSegment(Direction input, Direction output)
        {
            GridPos a = input.ToOffset();
            GridPos b = output.ToOffset();
            var turn = new GridPos(4, 4);
            Stroke(new GridPos(4 + a.X * 2, 4 + a.Y * 2), turn, new GridPos(4 + b.X * 2, 4 + b.Y * 2));
            ConveyorFlow flow = Flow(turn);
            Assert.That(flow.InputSide, Is.EqualTo(input));
            Assert.That(flow.OutputSide, Is.EqualTo(output));
            Assert.That(_service.Conveyors.GetConnections(turn).GetShape(), Is.EqualTo(ConveyorShape.Curve));
            AssertFlowInvariants();
        }

        [Test]
        public void OpposingOutputs_AreNotConnectedAndOldFlowsStayIntact()
        {
            Stroke(new GridPos(1, 2), new GridPos(2, 2));
            ConveyorFlow previous = Flow(new GridPos(2, 2));
            Stroke(new GridPos(4, 2), new GridPos(3, 2));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(2, 2)), Is.EqualTo(ConveyorConnections.Left));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(3, 2)), Is.EqualTo(ConveyorConnections.Right));
            Assert.That(Flow(new GridPos(2, 2)), Is.EqualTo(previous));
            AssertFlowInvariants();
        }

        [TestCase(Direction.Up)]
        [TestCase(Direction.Right)]
        [TestCase(Direction.Down)]
        [TestCase(Direction.Left)]
        public void OlderIsolatedPort_KeepsConfiguredDirectionWhenNewNeighborFacesBackwards(Direction direction)
        {
            var position = new GridPos(4, 4);
            _service.TryPlace(position, direction, GridTileIds.Conveyor);
            ConveyorFlow original = Flow(position);
            GridPos neighbor = position + direction.ToOffset();
            _service.TryPlace(neighbor, direction.Opposite(), GridTileIds.Conveyor);
            Assert.That(Flow(position), Is.EqualTo(original));
            Assert.That(Flow(neighbor).InputSide, Is.EqualTo(direction.Opposite()));
            AssertFlowInvariants();
        }

        [Test]
        public void DiagonalDrag_ProducesContinuousCardinalFlow()
        {
            Stroke(new GridPos(1, 1), new GridPos(4, 4));
            Assert.That(_map.Count, Is.EqualTo(7));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(3, 3)).Count(), Is.EqualTo(2));
            AssertFlowInvariants();
        }

        [Test]
        public void Loop_HasOneInputAndOneOutputAtEveryTile()
        {
            Stroke(new GridPos(1, 1), new GridPos(5, 1), new GridPos(5, 5), new GridPos(1, 5), new GridPos(1, 1));
            for (int y = 0; y < _map.Height; y++)
                for (int x = 0; x < _map.Width; x++)
                    if (_map.TryGet(new GridPos(x, y), out _))
                        Assert.That(_service.Conveyors.GetConnections(new GridPos(x, y)).Count(), Is.EqualTo(2));
            AssertFlowInvariants();
        }

        [Test]
        public void Spiral_AdjacentEndsStayOpenAndPathContinues()
        {
            var start = new GridPos(2, 2);
            var adjacent = new GridPos(2, 3);
            Stroke(start, new GridPos(4, 2), new GridPos(4, 4), new GridPos(2, 4), adjacent, new GridPos(1, 3), new GridPos(1, 1));
            Assert.That(_service.Conveyors.GetConnections(start), Is.EqualTo(ConveyorConnections.Right));
            Assert.That(_service.Conveyors.GetConnections(adjacent), Is.EqualTo(ConveyorConnections.Up | ConveyorConnections.Left));
            Assert.That(_service.Conveyors.GetConnections(new GridPos(1, 1)), Is.EqualTo(ConveyorConnections.Up));
            AssertFlowInvariants();
        }

        [Test]
        public void Candidates_CommitOnlyTheSelectedSide()
        {
            var position = new GridPos(4, 4);
            var left = position + Direction.Left.ToOffset();
            var up = position + Direction.Up.ToOffset();
            _service.TryPlacePath(left, Direction.Right, null);
            _service.TryPlacePath(up, Direction.Up, null);
            var candidates = new ConveyorPlacementCandidate[ConveyorConnectionService.MaxPlacementCandidates];
            int count = _service.Conveyors.GetPlacementCandidates(position, Direction.Right, candidates);
            Assert.That(count, Is.EqualTo(4));
            Assert.That(_service.Conveyors.GetConnections(left), Is.EqualTo(ConveyorConnections.None));
            int selected = Array.FindIndex(candidates, 0, count, candidate => candidate.Connections == ConveyorConnections.Left);
            Assert.That(selected, Is.GreaterThanOrEqualTo(0));
            Assert.That(_service.TryPlaceCandidate(candidates[selected], Direction.Right), Is.EqualTo(PlacementCheck.Ok));
            Assert.That(_service.Conveyors.GetConnections(position), Is.EqualTo(ConveyorConnections.Left));
            Assert.That(_service.Conveyors.GetConnections(up), Is.EqualTo(ConveyorConnections.None));
            AssertFlowInvariants();
        }

        [Test]
        public void Prediction_MatchesPlacementWithoutChangingNeighbors()
        {
            Stroke(new GridPos(1, 2), new GridPos(2, 2));
            ConveyorFlow before = Flow(new GridPos(2, 2));
            var position = new GridPos(2, 3);
            _service.Conveyors.PredictPlacement(position, Direction.Left, out ConveyorConnections mask, out ConveyorFlow predicted);
            Assert.That(Flow(new GridPos(2, 2)), Is.EqualTo(before));
            Assert.That(_map.Count, Is.EqualTo(2));
            _service.TryPlace(position, Direction.Left, GridTileIds.Conveyor);
            Assert.That(_service.Conveyors.GetConnections(position), Is.EqualTo(mask));
            Assert.That(Flow(position), Is.EqualTo(predicted));
            AssertFlowInvariants();
        }

        [Test]
        public void Rotation_ChangesIsolatedFlowButPreservesConnectedFlow()
        {
            var position = new GridPos(2, 2);
            _service.TryPlace(position, Direction.Up, GridTileIds.Conveyor);
            _service.TryRotate(position);
            Assert.That(Flow(position).OutputSide, Is.EqualTo(Direction.Right));
            _service.TryPlace(new GridPos(3, 2), Direction.Right, GridTileIds.Conveyor);
            ConveyorFlow connected = Flow(position);
            _service.TryRotate(position);
            Assert.That(Flow(position), Is.EqualTo(connected));
            AssertFlowInvariants();
        }

        [Test]
        public void ReversedFlow_ReversesPlaybackForSameModelPose()
        {
            Assert.That(new ConveyorFlow(Direction.Down, Direction.Up).GetPlaybackDirection(Direction.Up, ConveyorShape.Straight), Is.EqualTo(1));
            Assert.That(new ConveyorFlow(Direction.Up, Direction.Down).GetPlaybackDirection(Direction.Up, ConveyorShape.Straight), Is.EqualTo(-1));
            Assert.That(new ConveyorFlow(Direction.Up, Direction.Right).GetPlaybackDirection(Direction.Up, ConveyorShape.Curve), Is.EqualTo(1));
            Assert.That(new ConveyorFlow(Direction.Right, Direction.Up).GetPlaybackDirection(Direction.Up, ConveyorShape.Curve), Is.EqualTo(-1));
        }

        [Test]
        public void SeededEdits_AlwaysKeepOutInPairsAndExistingEdgeDirections()
        {
            var random = new Random(3217);
            var previousMasks = new ConveyorConnections[_map.Capacity];
            var previousFlows = new ConveyorFlow[_map.Capacity];
            for (int step = 0; step < 500; step++)
            {
                for (int index = 0; index < _map.Capacity; index++)
                {
                    var position = new GridPos(index % _map.Width, index / _map.Width);
                    previousMasks[index] = _service.Conveyors.GetConnections(position);
                    _service.Conveyors.TryGetFlow(position, out previousFlows[index]);
                }
                var changed = new GridPos(random.Next(_map.Width), random.Next(_map.Height));
                if (_map.TryGet(changed, out _)) _service.TryRemove(changed);
                else _service.TryPlace(changed, (Direction)random.Next(4), GridTileIds.Conveyor);
                for (int index = 0; index < _map.Capacity; index++)
                {
                    var position = new GridPos(index % _map.Width, index / _map.Width);
                    ConveyorConnections remaining = _service.Conveyors.GetConnections(position) & previousMasks[index];
                    if (remaining == ConveyorConnections.None) continue;
                    ConveyorFlow current = Flow(position);
                    for (int side = 0; side < 4; side++)
                        if ((remaining & ((Direction)side).ToConnection()) != 0)
                            Assert.That(current.GetPort((Direction)side), Is.EqualTo(previousFlows[index].GetPort((Direction)side)));
                }
                AssertFlowInvariants();
            }
        }

        private void Stroke(params GridPos[] points)
        {
            var stroke = new GridPlacementStroke(_service);
            stroke.BeginStroke(GridStrokeAction.Place, points[0].X + 0.5, points[0].Y + 0.5, Direction.Up, GridTileIds.Conveyor);
            for (int index = 1; index < points.Length; index++) stroke.ContinueStroke(points[index].X + 0.5, points[index].Y + 0.5, Direction.Up);
            stroke.EndStroke();
        }

        private ConveyorFlow Flow(GridPos position)
        {
            Assert.That(_service.Conveyors.TryGetFlow(position, out ConveyorFlow flow), Is.True);
            return flow;
        }

        private void AssertFlowInvariants()
        {
            for (int y = 0; y < _map.Height; y++)
                for (int x = 0; x < _map.Width; x++)
                {
                    var position = new GridPos(x, y);
                    if (!_service.Conveyors.TryGetFlow(position, out ConveyorFlow flow)) continue;
                    Assert.That(flow.InputSide, Is.Not.EqualTo(flow.OutputSide));
                    ConveyorConnections mask = _service.Conveyors.GetConnections(position);
                    for (int side = 0; side < 4; side++)
                    {
                        var direction = (Direction)side;
                        if ((mask & direction.ToConnection()) == 0) continue;
                        ConveyorPortState port = flow.GetPort(direction);
                        Assert.That(port, Is.Not.EqualTo(ConveyorPortState.None));
                        ConveyorFlow neighbor = Flow(position + direction.ToOffset());
                        Assert.That(neighbor.GetPort(direction.Opposite()), Is.EqualTo(port == ConveyorPortState.In ? ConveyorPortState.Out : ConveyorPortState.In));
                    }
                }
        }
    }
}
