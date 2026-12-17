using System.Collections.Generic;

namespace Mosaic.Core
{
    public sealed partial class ConveyorConnectionService
    {
        internal readonly struct DragTile : System.IEquatable<DragTile>
        {
            public DragTile(ConveyorFlow flow, ConveyorConnections links, ConveyorFlow? crossing = null)
            {
                Flow = flow;
                Links = links;
                Crossing = crossing;
            }

            public ConveyorFlow Flow { get; }
            public ConveyorConnections Links { get; }
            public ConveyorFlow? Crossing { get; }

            public DragTile WithLink(Direction side) => new DragTile(Flow, Links | side.ToConnection(), Crossing);
            public bool Equals(DragTile other)
                => Flow.Equals(other.Flow) && Links == other.Links && System.Nullable.Equals(Crossing, other.Crossing);
            public bool HasLink(Direction side) => (Links & side.ToConnection()) != 0;
        }

        internal PlacementCheck PlanDragStep(GridPos position, Direction direction, GridPos? previous,
            Direction? entry, out Dictionary<GridPos, DragTile?> changes, out Dictionary<GridPos, DragTile?> undo)
        {
            undo = null;
            changes = new Dictionary<GridPos, DragTile?>();
            DragTile? existing = ReadDragTile(position);
            if (!previous.HasValue && existing?.Crossing != null) return PlacementCheck.InvalidConnection;

            DragTile target = existing ?? new DragTile(InitialFlow(position, direction), ConveyorConnections.None);
            if (previous is GridPos sourcePosition)
            {
                if (!TrySetDragInput(position, target, direction.Opposite(), out target))
                    return PlacementCheck.InvalidConnection;

                if (IsFacilitySource(sourcePosition))
                {
                    if (!HasSourceOutlet(position, direction.Opposite())) return PlacementCheck.InvalidConnection;
                    target = new DragTile(target.Flow, target.Links & ~direction.Opposite().ToConnection(), target.Crossing);
                }
                else if (ReadDragTile(sourcePosition) is not DragTile source || HasSourceOutlet(sourcePosition, direction))
                    return PlacementCheck.InvalidConnection;
                else if (source.Crossing is ConveyorFlow crossing)
                {
                    if (!entry.HasValue || entry.Value.Opposite() != direction
                        || (source.Flow.InputSide != entry.Value && crossing.InputSide != entry.Value))
                        return PlacementCheck.InvalidConnection;
                    changes[sourcePosition] = source.WithLink(direction);
                }
                else changes[sourcePosition] = SetDragOutput(sourcePosition, source, direction, entry, changes);
            }

            changes[position] = target;
            foreach (var change in changes)
            {
                DragTile? before = ReadDragTile(change.Key);
                if (System.Nullable.Equals(before, change.Value)) continue;
                undo ??= new Dictionary<GridPos, DragTile?>();
                undo.Add(change.Key, before);
            }
            return PlacementCheck.Ok;
        }

        private DragTile SetDragOutput(GridPos position, DragTile tile, Direction output, Direction? entry,
            Dictionary<GridPos, DragTile?> changes)
        {
            ConveyorFlow flow = tile.Flow;
            var links = tile.Links | output.ToConnection();
            if (output == flow.OutputSide) return new DragTile(flow, links, tile.Crossing);
            if (entry.HasValue && flow.SecondaryInputSide == entry && output == entry.Value.Opposite()
                && flow.InputSide == flow.OutputSide.Opposite()
                && tile.HasLink(flow.InputSide) && tile.HasLink(flow.OutputSide))
                return new DragTile(new ConveyorFlow(flow.InputSide, flow.OutputSide), links, ConveyorFlow.Straight(output));

            Direction oldOutput = flow.OutputSide;
            if (tile.HasLink(oldOutput))
            {
                GridPos detached = position + oldOutput.ToOffset();
                if (ReadDragTile(detached) is DragTile neighbor)
                {
                    if (neighbor.Crossing.HasValue) PlanCrossingRemoval(detached, oldOutput.Opposite(), changes);
                    else changes[detached] = DisconnectDragInput(neighbor, oldOutput.Opposite());
                }
            }

            Direction primary = flow.InputSide;
            Direction? secondary = flow.SecondaryInputSide;
            if (primary == output)
            {
                primary = secondary ?? output.Opposite();
                secondary = null;
            }
            else if (secondary == output) secondary = null;

            return new DragTile(new ConveyorFlow(primary, output, secondary), links & ~oldOutput.ToConnection());
        }

        private bool TrySetDragInput(GridPos position, DragTile tile, Direction inlet, out DragTile result)
        {
            ConveyorFlow flow = tile.Flow;
            result = tile.WithLink(inlet);
            if (tile.Crossing is ConveyorFlow crossing)
                return inlet == flow.InputSide || inlet == crossing.InputSide;
            if (flow.GetPort(inlet) == ConveyorPortState.In) return true;
            if (flow.SecondaryInputSide.HasValue) return false;

            bool hasInput = tile.HasLink(flow.InputSide) || HasSourceOutlet(position, flow.InputSide);
            Direction output = flow.OutputSide;
            if (output == inlet)
            {
                output = inlet.Opposite();
                if (hasInput && output == flow.InputSide) output = inlet.RotateCW();
            }
            var updated = hasInput ? new ConveyorFlow(flow.InputSide, output, inlet) : new ConveyorFlow(inlet, output);
            result = new DragTile(updated, result.Links);
            return true;
        }

        // A severed output leaves two inputs merging into the surviving lane.
        // A severed input releases the opposite downstream endpoint.
        private void ReduceCrossing(GridPos position, Direction lost)
        {
            var changes = new Dictionary<GridPos, DragTile?>();
            PlanCrossingRemoval(position, lost, changes);
            foreach (var change in changes)
            {
                var state = change.Value.Value;
                SetDragTile(change.Key, state.Flow, state.Links, state.Crossing);
                if (_gameMap?.Get(change.Key) is BeltFacility belt) belt.SetFacing(state.Flow.OutputSide);
            }
        }

        private void PlanCrossingRemoval(GridPos position, Direction lost, Dictionary<GridPos, DragTile?> changes)
        {
            var tile = ReadDragTile(position).Value;
            var second = tile.Crossing.Value;
            bool primaryLost = tile.Flow.GetPort(lost) != ConveyorPortState.None;
            var keep = primaryLost ? second : tile.Flow;
            var broken = primaryLost ? tile.Flow : second;
            var links = tile.Links & ~lost.ToConnection();
            if (lost == broken.OutputSide)
                keep = new ConveyorFlow(keep.InputSide, keep.OutputSide, broken.InputSide);
            else
            {
                links &= ~broken.OutputSide.ToConnection();
                var next = position + broken.OutputSide.ToOffset();
                if (ReadDragTile(next) is DragTile downstream)
                {
                    if (downstream.Crossing.HasValue) PlanCrossingRemoval(next, broken.InputSide, changes);
                    else changes[next] = DisconnectDragInput(downstream, broken.InputSide);
                }
            }
            changes[position] = new DragTile(keep, links);
        }

        private static DragTile DisconnectDragInput(DragTile tile, Direction inlet)
        {
            ConveyorFlow flow = tile.Flow;
            if (flow.SecondaryInputSide is Direction secondary)
                flow = new ConveyorFlow(flow.InputSide == inlet ? secondary : flow.InputSide, flow.OutputSide);
            return new DragTile(flow, tile.Links & ~inlet.ToConnection(), tile.Crossing);
        }

        private DragTile? ReadDragTile(GridPos position)
            => TryGetFlow(position, out ConveyorFlow flow)
                ? new DragTile(flow, GetConnections(position), GetCrossingFlow(position))
                : (DragTile?)null;

    }

    public sealed partial class GridPlacementService
    {
        internal PlacementCheck TryApplyDragStep(GridPos position, Direction direction, GridPos? previous,
            Direction? entry, out Dictionary<GridPos, ConveyorConnectionService.DragTile?> undo)
        {
            undo = null;
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (!_tileIds.Contains(GridTileIds.Conveyor)) return PlacementCheck.InvalidTileType;
            if (_map.TryGet(position, out var tile) && tile.TileId != GridTileIds.Conveyor)
                return PlacementCheck.Occupied;
            var check = Conveyors.PlanDragStep(position, direction, previous, entry, out var changes, out undo);
            if (undo != null) ApplyDragTiles(changes, undo);
            return check;
        }

        internal void ApplyDragTiles(Dictionary<GridPos, ConveyorConnectionService.DragTile?> changes,
            Dictionary<GridPos, ConveyorConnectionService.DragTile?> changedCells = null)
        {
            var added = new List<GridPlacement>();
            var removed = new List<GridPos>();
            foreach (GridPos position in (changedCells ?? changes).Keys)
            {
                ConveyorConnectionService.DragTile? state = changes[position];
                if (state is ConveyorConnectionService.DragTile tile)
                {
                    if (_map.TryGet(position, out _)) _map.SetFacing(position, tile.Flow.OutputSide);
                    else
                    {
                        var placement = new GridPlacement(position, tile.Flow.OutputSide, GridTileIds.Conveyor);
                        _map.Add(placement);
                        added.Add(placement);
                    }
                    Conveyors.SetDragTile(position, tile.Flow, tile.Links, tile.Crossing);
                }
                else
                {
                    _map.Remove(position);
                    Conveyors.SetDragTile(position, null, ConveyorConnections.None, null);
                    removed.Add(position);
                }
            }
            foreach (var placement in added) _events.RaiseGridObjectPlaced(placement);
            foreach (var position in removed) _events.RaiseGridObjectRemoved(position);
            Conveyors.PublishChanges();
        }
    }
}
