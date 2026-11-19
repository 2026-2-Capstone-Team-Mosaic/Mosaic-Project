using System;

namespace Mosaic.Core
{
    /// <summary>
    /// 격자 좌표 (칸 단위 정수). X = 가로(오른쪽 +), Y = 세로(위쪽 +).
    /// 화면(3D)에서는 X → 월드 X, Y → 월드 Z로 바뀐다. 그 변환은 GridView 한 곳에서만 한다.
    /// </summary>
    /// <remarks>
    /// 왜 UnityEngine.Vector2Int를 안 쓰나:
    ///  - 처음엔 Core가 UnityEngine을 아예 못 쓰게 해서 자체 타입이 필요했다. 지금은 규칙을 풀었지만
    ///    (Core_규칙.md), "격자 칸 좌표"라는 뜻이 타입 이름에 드러나는 게 읽기 좋아서 그대로 둔다.
    ///  - Vector2Int를 쓰면 화면 좌표·UI 좌표와 섞여도 컴파일러가 못 잡아 준다. GridPos는 잡아 준다.
    /// struct인 이유: 정수 두 개짜리 작은 값이라 복사가 싸고, 딕셔너리 키로 많이 쓰여서
    ///  new 할 때마다 가비지가 생기면 안 된다.
    /// [Serializable]: 인스펙터(MapLayout 등)에 X, Y 칸이 보이게 하려고.
    /// IEquatable: Dictionary&lt;GridPos, …&gt; 키로 쓸 때 박싱 없이 빠르게 비교하려고.
    /// </remarks>
    [Serializable]
    public struct GridPos : IEquatable<GridPos>
    {
        public int X;
        public int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>좌표 + 방향 오프셋. 예: pos + Direction.Up.ToOffset() = 한 칸 위.</summary>
        public static GridPos operator +(GridPos a, GridPos b) => new GridPos(a.X + b.X, a.Y + b.Y);
        public static bool operator ==(GridPos a, GridPos b) => a.Equals(b);
        public static bool operator !=(GridPos a, GridPos b) => !a.Equals(b);

        public bool Equals(GridPos other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPos other && Equals(other);

        // 397은 흔히 쓰는 소수. (1,2)와 (2,1)이 같은 해시가 되지 않게 X에 곱해서 섞는다.
        public override int GetHashCode() => (X * 397) ^ Y;
        public override string ToString() => $"({X},{Y})";
    }
}
