using System.Collections.Generic;

namespace Mosaic.Core
{
    public sealed partial class PlacementService
    {
        // 정비 중에만 유효하다. 기존 설비 인스턴스를 유지해 설정과 시뮬레이션 순서를 보존한다.
        private sealed class Layout
        {
            public float MoneyDelta;
            public Facility[] Order;
            public readonly Dictionary<GridPos, (Facility Facility, Direction Facing, ConveyorConnectionService.DragTile? Belt)> Cells = new();

            public Layout(GridMap grid)
            {
                Order = new Facility[grid.Facilities.Count];
                for (int i = 0; i < Order.Length; i++)
                {
                    var f = Order[i] = grid.Facilities[i];
                    ConveyorConnectionService.DragTile? tile = f is BeltFacility belt
                        ? new ConveyorConnectionService.DragTile(belt.Flow, belt.Connections, belt.CrossingFlow) : null;
                    Cells.Add(f.Position, (f, f.Facing, tile));
                }
            }

            // A purchase changes the baseline of every past and future placement.
            public void IncludeExpansion(Facility dock, GridPos old, GridMap grid, int firstAdded)
            {
                Cells.Remove(old);
                Cells.Add(dock.Position, (dock, dock.Facing, null));

                int added = grid.Facilities.Count - firstAdded;
                if (added == 0) return;
                int start = Order.Length;
                System.Array.Resize(ref Order, start + added);
                // Work backwards so the downstream belt is already in Cells.
                for (int i = added - 1; i >= 0; i--)
                {
                    var belt = (BeltFacility)grid.Facilities[firstAdded + i];
                    Order[start + i] = belt;
                    var links = belt.Connections;
                    var next = belt.Position + Direction.Right.ToOffset();
                    // Only connect the extension to a receiver present in this layout.
                    if (Cells.TryGetValue(next, out var saved) && saved.Belt is ConveyorConnectionService.DragTile tile &&
                        (tile.Flow.GetPort(Direction.Left) == ConveyorPortState.In || tile.Crossing?.InputSide == Direction.Left))
                    {
                        links |= ConveyorConnections.Right;
                        Cells[next] = (saved.Facility, saved.Facing, tile.WithLink(Direction.Left));
                    }
                    else
                        links &= ~ConveyorConnections.Right;
                    Cells.Add(belt.Position, (belt, belt.Facing,
                        new ConveyorConnectionService.DragTile(belt.Flow, links, belt.CrossingFlow)));
                }
            }

            public bool Matches(GridMap grid)
            {
                if (MoneyDelta != 0f || Order.Length != grid.Facilities.Count) return false;
                for (int i = 0; i < Order.Length; i++)
                {
                    var f = Order[i];
                    if (grid.Facilities[i] != f) return false;
                    var saved = Cells[f.Position];
                    if (saved.Facing != f.Facing) return false;
                    if (f is BeltFacility belt && !saved.Belt.Value.Equals(
                        new ConveyorConnectionService.DragTile(belt.Flow, belt.Connections, belt.CrossingFlow))) return false;
                }
                return true;
            }
        }

        private const int HistoryLimit = 32;
        private readonly List<Layout> _undo = new();
        private readonly List<Layout> _redo = new();
        private Layout _before;
        private float _editStartMoney;
        internal bool Editing => _before != null;

        internal void IncludeExpansion(Facility dock, GridPos old, int firstAdded)
        {
            foreach (var layout in _undo) layout.IncludeExpansion(dock, old, _ctx.Grid, firstAdded);
            foreach (var layout in _redo) layout.IncludeExpansion(dock, old, _ctx.Grid, firstAdded);
        }

        private void ClearHistory()
        {
            _before = null;
            _undo.Clear();
            _redo.Clear();
        }

        public void BeginEdit()
        {
            if (!IsBuildAllowed || Editing) return;
            _editStartMoney = _economy.Money;
            _before = new Layout(_ctx.Grid);
        }

        public void FinishEdit(bool cancel = false)
        {
            var before = _before;
            _before = null;
            if (before == null) return;
            before.MoneyDelta = _editStartMoney - _economy.Money;
            if (before.Matches(_ctx.Grid)) return;
            if (cancel)
            {
                RestoreLayout(before);
                return;
            }
            if (_undo.Count == HistoryLimit) _undo.RemoveAt(0);
            _undo.Add(before);
            _redo.Clear();
        }

        public bool Undo() => MoveHistory(_undo, _redo);
        public bool Redo() => MoveHistory(_redo, _undo);

        private bool MoveHistory(List<Layout> from, List<Layout> to)
        {
            if (!IsBuildAllowed || _before != null || from.Count == 0) return false;
            var target = from[from.Count - 1];
            if (target.MoneyDelta < 0 && !_economy.CanAfford(-target.MoneyDelta)) return false;
            from.RemoveAt(from.Count - 1);
            to.Add(new Layout(_ctx.Grid) { MoneyDelta = -target.MoneyDelta });
            RestoreLayout(target);
            return true;
        }

        private void RestoreLayout(Layout target)
        {
            var grid = _ctx.Grid;
            // 이웃 연결도 기록해 두었으므로 중간에 교차로를 다시 계산하지 않는다.
            for (int i = grid.Facilities.Count - 1; i >= 0; i--)
            {
                var f = grid.Facilities[i];
                if (target.Cells.TryGetValue(f.Position, out var saved) && saved.Facility == f) continue;
                if (f is BeltFacility) Conveyors.SetDragTile(f.Position, null, ConveyorConnections.None, null);
                RemoveInternal(f, 0f);
            }

            for (int i = 0; i < target.Order.Length; i++)
            {
                var f = target.Order[i];
                var saved = target.Cells[f.Position];
                bool added = grid.Get(f.Position) == null;
                bool rotated = f.Facing != saved.Facing;
                if (added)
                {
                    f.SetFacing(saved.Facing);
                    grid.Add(f, i);
                }
                else if (rotated && grid.TryRotate(f, saved.Facing) != BuildCheck.Ok)
                    throw new System.InvalidOperationException($"Cannot restore footprint at {f.Position}");
                if (f is BeltFacility belt && saved.Belt is ConveyorConnectionService.DragTile tile &&
                    (added || !tile.Equals(new ConveyorConnectionService.DragTile(belt.Flow, belt.Connections, belt.CrossingFlow))))
                    Conveyors.SetDragTile(f.Position, tile.Flow, tile.Links, tile.Crossing);
                if (added)
                {
                    f.OnPlaced();
                    _ctx.Events.RaiseFacilityPlaced(f);
                }
                else if (rotated) _ctx.Events.RaiseFacilityChanged(f);
            }
            Conveyors.PublishChanges();
            if (target.MoneyDelta != 0f) _economy.SetMoney(_economy.Money + target.MoneyDelta);
        }
    }
}
