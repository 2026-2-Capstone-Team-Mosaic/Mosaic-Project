using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 배치 데모의 고정 크기 점유 저장소. 좌표를 연속 배열 인덱스로 변환해 조회 시 할당하지 않는다.
    /// 설비 동작을 가진 문서의 GridMap과 구분하며, 점유 변경은 서비스만 허용한다.
    /// </summary>
    public sealed class GridPlacementMap
    {
        private readonly GridPlacement[] _placements;
        private readonly bool[] _isOccupied;

        public GridPlacementMap(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;
            int capacity = checked(width * height);
            _placements = new GridPlacement[capacity];
            _isOccupied = new bool[capacity];
        }

        public int Width { get; }
        public int Height { get; }
        public int Count { get; private set; }
        public int Capacity => _placements.Length;

        public bool IsInside(GridPos position)
            => position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height;

        public bool TryGet(GridPos position, out GridPlacement placement)
        {
            placement = default;
            if (!IsInside(position)) return false;
            int index = GetIndex(position);
            if (!_isOccupied[index]) return false;
            placement = _placements[index];
            return true;
        }

        internal void Add(GridPlacement placement)
        {
            int index = GetIndex(placement.Position);
            _placements[index] = placement;
            _isOccupied[index] = true;
            Count++;
        }

        internal void Remove(GridPos position)
        {
            int index = GetIndex(position);
            _isOccupied[index] = false;
            _placements[index] = default;
            Count--;
        }

        internal void SetFacing(GridPos position, Direction facing)
        {
            int index = GetIndex(position);
            _placements[index] = new GridPlacement(position, facing, _placements[index].TileId);
        }

        private int GetIndex(GridPos position) => position.Y * Width + position.X;
    }
}
