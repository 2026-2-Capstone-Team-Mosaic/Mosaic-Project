namespace Mosaic.Core
{
    /// <summary>물건 종류. 출고구 A/B와 짝을 이룬다. 종류가 늘면 여기에 추가.</summary>
    public enum ItemType
    {
        A = 0,
        B = 1,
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
        /// <summary>품목별 고정 번호. 입고 순서, 날짜, 모양과 관계없이 같은 종류는 같은 번호를 쓴다.</summary>
        public int Number => (int)Type;
        public ItemType Type { get; }
        public ItemShape Shape { get; }
        /// <summary>종류별 당일 생성 순번. 표시용 물품 번호와 별도로 집계한다.</summary>
        public int SerialOfDay { get; }
        /// <summary>입고 시각 (선입선출·최신 입고 기준).</summary>
        public float BornAt { get; }
        /// <summary>유통기한 종류(초).</summary>
        public float Lifetime { get; }

        /// <summary>상하는 시각 (임박순 기준).</summary>
        public float Deadline => BornAt + Lifetime;
        public string Label => Type.ToString() + Number;
        /// <summary>같은 품목의 개별 상자를 비교하는 주문 피드백용 표시.</summary>
        public string UnitLabel => $"{Label} #{SerialOfDay}";

        public float RemainingLife(float now) => Deadline - now;
        public bool IsExpired(float now) => now >= Deadline;

        public override string ToString() => $"{Label}(born {BornAt:0.0}, life {Lifetime:0})";
    }
}
