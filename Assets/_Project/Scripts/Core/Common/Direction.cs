namespace Mosaic.Core
{
    /// <summary>
    /// 절대 방향(격자 기준, 화면 위 = Up).
    /// 값을 0,1,2,3 시계 방향 순서로 둔 이유: 회전을 "+1 하고 % 4" 같은 산수로 끝낼 수 있어서.
    /// 화면 회전도 같은 숫자로 계산한다: Y축 회전 = 90° × (int)방향 (GridView.FacingToRotation).
    /// </summary>
    public enum Direction
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3,
    }

    /// <summary>
    /// 설비가 바라보는 방향 기준의 상대 방향.
    /// 분류기 "왼쪽 출구"처럼, 설비를 돌려도 의미가 유지돼야 하는 설정에 쓴다.
    /// 실제 칸을 찾을 땐 ToWorld()로 절대 방향으로 바꾼다.
    /// </summary>
    public enum RelativeSide
    {
        Forward,
        Left,
        Right,
        Back,
    }

    /// <summary>
    /// Direction에 붙이는 확장 메서드. <c>dir.Opposite()</c>처럼 enum에 메서드가 있는 것처럼 쓸 수 있다.
    /// (C# enum은 메서드를 직접 못 가져서 static 클래스 + this 매개변수로 붙인다.)
    /// </summary>
    public static class DirectionExtensions
    {
        /// <summary>네 방향 전체. foreach로 이웃 칸을 다 볼 때 쓴다. 매번 배열 안 만들게 static으로 하나만.</summary>
        public static readonly Direction[] All = { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

        /// <summary>반대 방향. 위↔아래, 왼↔오. (+2 하면 반 바퀴)</summary>
        public static Direction Opposite(this Direction d) => (Direction)(((int)d + 2) % 4);
        /// <summary>시계 방향 90° 회전. (설치 중 R 키)</summary>
        public static Direction RotateCW(this Direction d) => (Direction)(((int)d + 1) % 4);
        /// <summary>반시계 방향 90° 회전. +3은 -1과 같은데, 음수 % 를 피하려고 +3을 쓴다.</summary>
        public static Direction RotateCCW(this Direction d) => (Direction)(((int)d + 3) % 4);

        /// <summary>방향 → 한 칸 이동량. 예: Up → (0, +1). 이웃 칸 = pos + dir.ToOffset().</summary>
        public static GridPos ToOffset(this Direction d)
        {
            switch (d)
            {
                case Direction.Up: return new GridPos(0, 1);
                case Direction.Right: return new GridPos(1, 0);
                case Direction.Down: return new GridPos(0, -1);
                default: return new GridPos(-1, 0);
            }
        }

        /// <summary>
        /// 상대 방향 → 절대 방향. 예: 오른쪽을 보는 분류기(facing=Right)의 "왼쪽"(Left)은 절대 Up.
        /// </summary>
        public static Direction ToWorld(this RelativeSide side, Direction facing)
        {
            switch (side)
            {
                case RelativeSide.Forward: return facing;
                case RelativeSide.Left: return facing.RotateCCW();
                case RelativeSide.Right: return facing.RotateCW();
                default: return facing.Opposite();
            }
        }
    }
}
