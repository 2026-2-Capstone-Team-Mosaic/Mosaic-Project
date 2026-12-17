using Mosaic.Core;

namespace Mosaic.Tests
{
    /// <summary>
    /// 물건·주문 만들기 도우미. 게임 전체(GameSession)를 참조하지 않아서
    /// 창고·꺼내기 코드만 넣은 초기 단계에서도 테스트를 돌릴 수 있다.
    /// </summary>
    public static class TestItems
    {
        /// <summary>테스트용 물건은 지정한 id를 표시 번호로도 쓴다(라벨 "A{id}").</summary>
        public static Item MakeItem(int id, float bornAt, float lifetime, ItemType type = ItemType.A,
                                    ItemShape shape = ItemShape.Circle)
            => new Item(id, type, shape, id, bornAt, lifetime, number: id);

        /// <summary>출고구 "A"의 A 물건 1개짜리 주문. 0초에 생성, 30초 제한.</summary>
        public static Order MakeOrder(OrderKind kind, ItemShape shape = ItemShape.None)
            => new Order(1, "A", ItemType.A, kind, shape, 1, 0f, 30f);
    }
}
