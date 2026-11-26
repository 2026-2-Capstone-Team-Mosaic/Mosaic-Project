namespace Mosaic.Core
{
    /// <summary>한 칸에 배치된 오브젝트의 불변 데이터. 화면 오브젝트를 참조하지 않는다.</summary>
    public readonly struct GridPlacement
    {
        public GridPlacement(GridPos position, Direction facing)
            : this(position, facing, GridTileIds.Default)
        {
        }

        public GridPlacement(GridPos position, Direction facing, string tileId)
        {
            Position = position;
            Facing = facing;
            TileId = tileId;
        }

        public GridPos Position { get; }
        public Direction Facing { get; }
        public string TileId { get; }
    }
}
