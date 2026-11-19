using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 배치·삭제의 유일한 진입점. 입력과 화면이 점유 데이터를 직접 바꾸지 않도록 한다.
    /// 현재는 정비 전용 데모이며, 이후 게임 흐름에서 IsBuildAllowed를 제어할 수 있다.
    /// </summary>
    public sealed class GridPlacementService
    {
        private readonly GridPlacementMap _map;
        private readonly GameEvents _events;

        public GridPlacementService(GridPlacementMap map, GameEvents events)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _events = events ?? throw new ArgumentNullException(nameof(events));
        }

        public bool IsBuildAllowed { get; set; }
        public GridPlacementMap Map => _map;

        public PlacementCheck CanPlace(GridPos position)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (_map.TryGet(position, out _)) return PlacementCheck.Occupied;
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryPlace(GridPos position, Direction facing)
        {
            PlacementCheck check = CanPlace(position);
            if (check != PlacementCheck.Ok) return check;
            if (facing < Direction.Up || facing > Direction.Left) return PlacementCheck.InvalidDirection;

            var placement = new GridPlacement(position, facing);
            _map.Add(placement);
            _events.RaiseGridObjectPlaced(placement);
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryRemove(GridPos position)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (!_map.TryGet(position, out _)) return PlacementCheck.Empty;

            _map.Remove(position);
            _events.RaiseGridObjectRemoved(position);
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryRotate(GridPos position, bool isClockwise = true)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (!_map.TryGet(position, out GridPlacement placement)) return PlacementCheck.Empty;

            Direction facing = isClockwise ? placement.Facing.RotateCW() : placement.Facing.RotateCCW();
            _map.SetFacing(position, facing);
            _map.TryGet(position, out GridPlacement rotated);
            _events.RaiseGridObjectRotated(rotated);
            return PlacementCheck.Ok;
        }
    }
}
