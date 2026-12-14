using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 배치·삭제의 유일한 진입점. 입력과 화면이 점유 데이터를 직접 바꾸지 않도록 한다.
    /// 현재는 정비 전용 데모이며, 이후 게임 흐름에서 IsBuildAllowed를 제어할 수 있다.
    /// </summary>
    public sealed partial class GridPlacementService
    {
        private readonly GridPlacementMap _map;
        private readonly GameEvents _events;
        private readonly HashSet<string> _tileIds;

        public GridPlacementService(GridPlacementMap map, GameEvents events)
            : this(map, events, new[] { GridTileIds.Default })
        {
        }

        public GridPlacementService(GridPlacementMap map, GameEvents events, IEnumerable<string> tileIds, bool allowConveyorMerge = false)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            if (tileIds == null) throw new ArgumentNullException(nameof(tileIds));
            _tileIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string tileId in tileIds)
            {
                if (string.IsNullOrWhiteSpace(tileId)) throw new ArgumentException("타일 ID는 비어 있을 수 없습니다.", nameof(tileIds));
                if (DefaultTileId == null) DefaultTileId = tileId;
                if (!_tileIds.Add(tileId)) throw new ArgumentException("타일 ID가 중복되었습니다: " + tileId, nameof(tileIds));
            }
            if (_tileIds.Count == 0) throw new ArgumentException("타일 종류가 하나 이상 필요합니다.", nameof(tileIds));
            Conveyors = new ConveyorConnectionService(_map, _events, allowConveyorMerge);
        }

        public bool IsBuildAllowed { get; set; }
        public GridPlacementMap Map => _map;
        public string DefaultTileId { get; }
        public ConveyorConnectionService Conveyors { get; }

        public PlacementCheck CanPlace(GridPos position)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (_map.TryGet(position, out _)) return PlacementCheck.Occupied;
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryPlace(GridPos position, Direction facing)
            => TryPlace(position, facing, DefaultTileId);

        public PlacementCheck TryPlace(GridPos position, Direction facing, string tileId, GridPos? previousInStroke = null)
        {
            PlacementCheck check = CanPlace(position);
            if (check != PlacementCheck.Ok) return check;
            if (facing < Direction.Up || facing > Direction.Left) return PlacementCheck.InvalidDirection;
            if (tileId == null || !_tileIds.Contains(tileId)) return PlacementCheck.InvalidTileType;

            var placement = new GridPlacement(position, facing, tileId);
            _map.Add(placement);
            Conveyors.HandlePlaced(placement, previousInStroke);
            _events.RaiseGridObjectPlaced(placement);
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryRemove(GridPos position)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (!_map.TryGet(position, out _)) return PlacementCheck.Empty;

            _map.Remove(position);
            Conveyors.HandleRemoved(position);
            _events.RaiseGridObjectRemoved(position);
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryPlaceCandidate(ConveyorPlacementCandidate candidate, Direction facing)
        {
            PlacementCheck check = CheckConveyorPlacement(candidate.Position, facing);
            if (check != PlacementCheck.Ok) return check;
            if (!Conveyors.IsCandidateValid(candidate)) return PlacementCheck.InvalidConnection;
            var placement = new GridPlacement(candidate.Position, facing, GridTileIds.Conveyor);
            _map.Add(placement);
            Conveyors.HandlePlacedCandidate(placement, candidate);
            _events.RaiseGridObjectPlaced(placement);
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryPlacePath(GridPos position, Direction facing, GridPos? previous)
        {
            PlacementCheck check = CheckConveyorPlacement(position, facing);
            if (check != PlacementCheck.Ok) return check;
            if (!Conveyors.TryPredictPath(position, facing, previous, out _)) return PlacementCheck.InvalidConnection;
            var placement = new GridPlacement(position, facing, GridTileIds.Conveyor);
            _map.Add(placement);
            Conveyors.HandlePlaced(placement, previous, false);
            _events.RaiseGridObjectPlaced(placement);
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        public PlacementCheck TryConnectPath(GridPos from, GridPos to, bool allowReorientingTarget = false)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(from) || !_map.IsInside(to)) return PlacementCheck.OutOfBounds;
            if (!Conveyors.TryConnectPath(from, to, allowReorientingTarget)) return PlacementCheck.InvalidConnection;
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        private PlacementCheck CheckConveyorPlacement(GridPos position, Direction facing)
        {
            PlacementCheck check = CanPlace(position);
            if (check != PlacementCheck.Ok) return check;
            if (facing < Direction.Up || facing > Direction.Left) return PlacementCheck.InvalidDirection;
            return _tileIds.Contains(GridTileIds.Conveyor) ? PlacementCheck.Ok : PlacementCheck.InvalidTileType;
        }

        public PlacementCheck TryRotate(GridPos position, bool isClockwise = true)
        {
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!_map.IsInside(position)) return PlacementCheck.OutOfBounds;
            if (!_map.TryGet(position, out GridPlacement placement)) return PlacementCheck.Empty;

            Direction facing = isClockwise ? placement.Facing.RotateCW() : placement.Facing.RotateCCW();
            _map.SetFacing(position, facing);
            Conveyors.HandleRotated(position, facing);
            _map.TryGet(position, out GridPlacement rotated);
            _events.RaiseGridObjectRotated(rotated);
            Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }
    }
}
