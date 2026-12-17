using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 개별 물건의 Id와 당일 종류별 일련번호를 매긴다. 고정 품목 번호는 ItemType이 정한다.
    /// SimContext.Items로 접근하고, 지금은 InboundScheduler(입고)만 물건을 만든다.
    /// </summary>
    public sealed class ItemFactory
    {
        // 종류별 마지막 일련번호. A가 몇 개 나왔고 B가 몇 개 나왔는지 따로 센다.
        private readonly Dictionary<ItemType, int> _serialByType = new Dictionary<ItemType, int>();

        // 다음에 줄 전체 Id (종류 상관없이 1부터 증가).
        private int _nextId = 1;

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
        /// <param name="name">화면 이름(물건 목록). 없으면 종류 글자+번호로 표시.</param>
        public Item Create(ItemType type, ItemShape shape, float lifetime, float now, string name = null)
        {
            // 처음 나오는 종류면 TryGetValue가 serial = 0을 준다 → ++ 해서 1번부터.
            _serialByType.TryGetValue(type, out int serial);
            serial++;
            _serialByType[type] = serial;
            return new Item(_nextId++, type, shape, serial, now, lifetime, name);
        }
    }
}
