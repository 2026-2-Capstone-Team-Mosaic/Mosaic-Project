using System.Collections.Generic;

namespace Mosaic.Core
{
    public sealed partial class PlacementService
    {
        // 정비 중에만 유효하다. 기존 설비 인스턴스를 유지해 설정과 시뮬레이션 순서를 보존한다.
        private sealed class Layout
        {
            public readonly float Money;
            public readonly Facility[] Order;
            public readonly Dictionary<GridPos, (Facility Facility, Direction Facing, ConveyorConnectionService.DragTile? Belt)> Cells = new();

            public Layout(GridMap grid, float money)
            {
                Money = money;
                Order = new Facility[grid.Facilities.Count];
                for (int i = 0; i < Order.Length; i++)
                {
                    var f = Order[i] = grid.Facilities[i];
                    ConveyorConnectionService.DragTile? tile = f is BeltFacility belt
                        ? new ConveyorConnectionService.DragTile(belt.Flow, belt.Connections, belt.CrossingFlow) : null;
                    Cells.Add(f.Position, (f, f.Facing, tile));
                }
            }

            public bool Matches(GridMap grid, float money)
            {
                if (money != Money || Order.Length != grid.Facilities.Count) return false;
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

        private void ClearHistory()
        {
            _before = null;
            _undo.Clear();
            _redo.Clear();
        }

        public void BeginEdit()
        {
            if (IsBuildAllowed && _before == null) _before = new Layout(_ctx.Grid, _economy.Money);
        }

        public void FinishEdit(bool cancel = false)
        {
            var before = _before;
            _before = null;
            if (before == null || before.Matches(_ctx.Grid, _economy.Money)) return;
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
            from.RemoveAt(from.Count - 1);
            to.Add(new Layout(_ctx.Grid, _economy.Money));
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
            if (_economy.Money != target.Money) _economy.SetMoney(target.Money);
        }
    }
}
