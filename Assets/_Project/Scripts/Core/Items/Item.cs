namespace Mosaic.Core
{
    /// <summary>
    /// 물건 종류. 숫자 값이 곧 "물건 번호"이고, 해시 분류기는 이 번호 % N으로 출구를 고른다.
    /// 이름·주문 방식 같은 설정은 ItemCatalog(BalanceSettings.Items)에 있다.
    /// </summary>
    /// <remarks>
    /// 값을 명시하는 이유: 번호가 게임 규칙(% N)에 그대로 쓰이고, 에셋에도 숫자로 저장되기 때문.
    /// 순서를 바꾸거나 중간에 끼워 넣으면 기존 에셋의 물건 종류가 통째로 바뀐다. 새 종류는 끝에 추가.
    /// </remarks>
    public enum ItemType
    {
        A = 0, // 도서
        B = 1, // 장난감
        C = 2, // 통조림
        D = 3, // 우유
        E = 4, // 계란
        F = 5, // 생수
    }

    /// <summary>상품 모양(상품 지정 주문·해시 창고용). 숫자 대신 모양을 쓰는 건 입고 순번과 헷갈리지 않게 하려고.</summary>
    public enum ItemShape
    {
        None,
        Circle,
        Triangle,
        Square,
        Diamond,
        Star,
        Heart,
    }

    /// <summary>
    /// 물건 하나. 만들어진 뒤에는 값이 바뀌지 않는다(불변).
    /// 불변으로 두는 이유: 여러 창고·심판·UI가 같은 물건을 참조해도 몰래 값이 바뀌는 버그가 없도록.
    /// </summary>
    public sealed class Item
    {
        public Item(int id, ItemType type, ItemShape shape, int serialOfDay, float bornAt, float lifetime)
        {
            Id = id;
            Type = type;
            Shape = shape;
            SerialOfDay = serialOfDay;
            BornAt = bornAt;
            Lifetime = lifetime;
        }

        /// <summary>그날 안에서 유일한 번호. 같은 시각 비교 시 동점 처리에 쓴다.</summary>
        public int Id { get; }
        public ItemType Type { get; }
        public ItemShape Shape { get; }
        /// <summary>종류별 그날 몇 번째로 들어왔는지 (A12 의 12).</summary>
        public int SerialOfDay { get; }
        /// <summary>입고 시각 (선입선출·최신 입고 기준).</summary>
        public float BornAt { get; }
        /// <summary>유통기한 종류(초).</summary>
        public float Lifetime { get; }

        /// <summary>상하는 시각 (임박순 기준).</summary>
        public float Deadline => BornAt + Lifetime;
        public string Label => Type.ToString() + SerialOfDay;

        public float RemainingLife(float now) => Deadline - now;
        public bool IsExpired(float now) => now >= Deadline;

        public override string ToString() => $"{Label}(born {BornAt:0.0}, life {Lifetime:0})";
    }
}
