using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 물건 생성 담당. 물건 번호(Id, 종류별 일련번호) 매기는 규칙을 한 곳에 모아 둔다.
    /// SimContext.Items로 접근하고, 지금은 InboundScheduler(입고)만 물건을 만든다.
    /// </summary>
    /// <remarks>
    /// 왜 그냥 new Item(...)을 여기저기서 안 하나:
    ///  번호가 겹치거나 건너뛰면 "A12 다음이 A14" 같은 이상한 화면이 나오고, 동점 판정(Id)도 틀어진다.
    ///  만드는 곳을 하나로 모으면 번호 규칙이 바뀌어도 여기만 고치면 된다.
    /// </remarks>
    public sealed class ItemFactory
    {
        // 종류별 마지막 일련번호. A가 몇 개 나왔고 B가 몇 개 나왔는지 따로 센다.
        private readonly Dictionary<ItemType, int> _serialByType = new Dictionary<ItemType, int>();

        // 다음에 줄 전체 Id (종류 상관없이 1부터 증가).
        private int _nextId = 1;

        // 물품 번호는 날짜가 바뀌거나 같은 날을 다시 시작해도 유지된다.
        public int NumberA { get; private set; } = 1;
        public int NumberB { get; private set; } = 2;

        public bool TrySetNumbers(int numberA, int numberB)
        {
            if (!Item.IsValidNumber(numberA) || !Item.IsValidNumber(numberB)) return false;
            NumberA = numberA;
            NumberB = numberB;
            return true;
        }

        /// <summary>
        /// 하루 시작(운영 시작) 시 Simulation.StartRun()이 호출한다.
        /// 남은 재고는 하루 끝에 전부 반송되므로, 번호를 1부터 다시 매겨도 겹칠 물건이 없다.
        /// </summary>
        public void ResetDay()
        {
            _serialByType.Clear();
            _nextId = 1;
        }

        /// <summary>새 물건 하나를 만든다.</summary>
        /// <param name="lifetime">유통기한 길이(초).</param>
        /// <param name="now">지금 시뮬레이션 시각. 입고 시각(BornAt)이 된다.</param>
        public Item Create(ItemType type, ItemShape shape, float lifetime, float now)
        {
            // 처음 나오는 종류면 TryGetValue가 serial = 0을 준다 → ++ 해서 1번부터.
            _serialByType.TryGetValue(type, out int serial);
            serial++;
            _serialByType[type] = serial;
            return new Item(_nextId++, type, shape, serial, now, lifetime,
                type == ItemType.A ? NumberA : NumberB);
        }
    }
}
