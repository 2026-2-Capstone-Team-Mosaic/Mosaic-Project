namespace Mosaic.Core
{
    public enum PlacementCheck
    {
        Ok,
        NotBuildPhase,
        OutOfBounds,
        Occupied,
        Empty,
        InvalidDirection,
        InvalidTileType,
        InvalidConnection,
        Blocked,
        Locked,
        NotEnoughMoney,
        NotRemovable,
    }
}
