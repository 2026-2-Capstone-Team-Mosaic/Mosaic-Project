using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 물건 생성 담당. 물건 번호(Id, 종류별 일련번호) 매기는 규칙을 한 곳에 모아 둔다.
    /// SimContext.Items로 접근하고, 지금은 InboundScheduler(입고)만 물건을 만든다.
    /// </summary>
    /// <remarks>
    /// 당일 판정용 Id와 별도로 표시용 번호는 종류와 날짜에 관계없이 실제 입고마다 증가한다.
    /// </remarks>
    public sealed class ItemFactory
    {
        // 종류별 마지막 일련번호. A가 몇 개 나왔고 B가 몇 개 나왔는지 따로 센다.
        private readonly Dictionary<ItemType, int> _serialByType = new Dictionary<ItemType, int>();

        // 다음에 줄 전체 Id (종류 상관없이 1부터 증가).
        private int _nextId = 1;
        internal int NextNumber { get; set; }

        /// <summary>
        /// 하루 시작(운영 시작) 시 Simulation.StartRun()이 호출한다.
        /// 당일 Id와 종류별 순번만 초기화한다.
        /// </summary>
        public void ResetDay()
        {
            _serialByType.Clear();
            _nextId = 1;
        }

        /// <summary>새 물건 하나를 만든다.</summary>
        /// <param name="lifetime">유통기한 길이(초).</param>
        /// <param name="now">지금 시뮬레이션 시각. 입고 시각(BornAt)이 된다.</param>
        /// <param name="admitted">입고 거부 이벤트용 물품은 번호를 소비하지 않는다.</param>
        public Item Create(ItemType type, ItemShape shape, float lifetime, float now, bool admitted = true)
        {
            // 처음 나오는 종류면 TryGetValue가 serial = 0을 준다 → ++ 해서 1번부터.
            _serialByType.TryGetValue(type, out int serial);
            serial++;
            _serialByType[type] = serial;
            return new Item(_nextId++, type, shape, serial, now, lifetime, admitted ? NextNumber++ : -1);
        }
    }
}
