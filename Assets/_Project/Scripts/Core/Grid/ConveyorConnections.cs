using System;

namespace Mosaic.Core
{
    [Flags]
    public enum ConveyorConnections : byte
    {
        None = 0,
        Up = 1,
        Right = 2,
        Down = 4,
        Left = 8,
    }

    public enum ConveyorShape
    {
        End,
        Straight,
        Curve,
        Merge,
        Cross,
    }

    /// <summary>연결 데이터로부터 모델 형태와 회전을 계산한다. 모델의 기준 연결은 위쪽과 오른쪽이다.</summary>
    public static class ConveyorConnectionRules
    {
        public const int MaxConnections = 2;

        public static ConveyorConnections ToConnection(this Direction direction)
            => (ConveyorConnections)(1 << (int)direction);

        public static int Count(this ConveyorConnections connections)
        {
            int bits = (byte)connections;
            int count = 0;
            while (bits != 0)
            {
                bits &= bits - 1;
                count++;
            }
            return count;
        }

        public static ConveyorShape GetShape(this ConveyorConnections connections)
        {
            if (connections.Count() == 4) return ConveyorShape.Cross;
            if (connections.Count() == 3) return ConveyorShape.Merge;
            if (connections.Count() < MaxConnections) return ConveyorShape.End;
            return connections == (ConveyorConnections.Up | ConveyorConnections.Down)
                || connections == (ConveyorConnections.Left | ConveyorConnections.Right)
                ? ConveyorShape.Straight : ConveyorShape.Curve;
        }

        public static Direction GetFacing(this ConveyorConnections connections, Direction fallback)
        {
            if (connections.GetShape() == ConveyorShape.Merge) return fallback;
            if (connections == ConveyorConnections.None) return fallback;
            if (connections.GetShape() == ConveyorShape.Straight)
                return (connections & ConveyorConnections.Up) != 0 ? Direction.Up : Direction.Right;
            for (int index = 0; index < 4; index++)
            {
                var facing = (Direction)index;
                ConveyorConnections expected = facing.ToConnection();
                if (connections.GetShape() == ConveyorShape.Curve) expected |= facing.RotateCW().ToConnection();
                if (connections == expected) return facing;
            }
            return fallback;
        }
    }
}
