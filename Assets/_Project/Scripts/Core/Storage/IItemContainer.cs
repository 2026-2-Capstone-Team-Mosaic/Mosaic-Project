using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 창고가 물건을 찾은 방식. 게임 속 시간 계산과 결과 화면 표시에 쓴다.
    /// </summary>
    public enum PickMethod
    {
        FrontOnly,     // 맨 앞만 확인 (큐·스택·힙) — 확인 1번, 빠름
        Scan,          // 하나씩 뒤짐 (기본 창고, 또는 상품 지정 예외) — 개수만큼 느림
        DirectLookup,  // 바로 찾아감 (해시 + 상품 지정) — 확인 1번
    }

    /// <summary>
    /// 창고가 "이 주문이면 나는 이걸 내놓겠다"고 제안한 결과. 아직 꺼내지 않은 상태(창고 내용 그대로).
    /// </summary>
    /// <remarks>
    /// 확인 시간(SearchSeconds)과 꺼내는 시간(TakeSeconds)을 나눠 둔 이유:
    ///  출고구 옆 창고 여러 개를 차례로 확인하면 확인 시간은 전부 더하지만,
    ///  실제로 꺼내는 건 한 곳뿐이라 꺼내는 시간은 고른 창고 것만 더해야 해서.
    /// readonly struct인 이유: 매 꺼내기마다 여러 개 만들어지는 작은 값이라 힙 할당을 피하고, 만든 뒤 안 바뀌게.
    /// </remarks>
    public readonly struct ContainerProposal
    {
        public ContainerProposal(IItemContainer container, Item candidate, float searchSeconds, float takeSeconds,
                                 int checkedCount, PickMethod method)
        {
            Container = container;
            Candidate = candidate;
            SearchSeconds = searchSeconds;
            TakeSeconds = takeSeconds;
            CheckedCount = checkedCount;
            Method = method;
        }

        /// <summary>제안한 창고.</summary>
        public IItemContainer Container { get; }
        /// <summary>내놓겠다는 물건. 맞는 게 없으면 null.</summary>
        public Item Candidate { get; }
        /// <summary>확인(찾기)에 걸린 게임 속 시간(초). 후보가 없어도 확인은 했으니 시간이 든다.</summary>
        public float SearchSeconds { get; }
        /// <summary>실제로 꺼내는 데 걸릴 시간(초). 후보가 없으면 0.</summary>
        public float TakeSeconds { get; }
        /// <summary>몇 개를 들여다봤나. 결과 화면의 "n개 뒤짐" 표시용.</summary>
        public int CheckedCount { get; }
        public PickMethod Method { get; }

        public bool HasCandidate => Candidate != null;
        public float TotalSeconds => SearchSeconds + TakeSeconds;
    }

    /// <summary>
    /// 창고 안의 "자료구조". 넣기·꺼내기 규칙만 담당한다.
    /// 구현: BasicContainer(기본), QueueContainer(큐), StackContainer(스택), HeapContainer(힙), HashContainer(해시).
    /// </summary>
    /// <remarks>
    /// 창고 타일(StorageFacility)과 분리한 이유:
    ///  타일은 격자·벨트 연결·유통기한 폐기를 담당하고, 자료구조는 넣기/꺼내기 규칙만 담당한다.
    ///  → 덱(deque), 정렬된 배열 같은 새 구조는 이걸 구현(보통 ItemContainerBase 상속)하면 창고로 바로 쓸 수 있다.
    /// 솔직히 모든 구현이 ItemContainerBase를 상속하므로 이 인터페이스는 없어도 동작은 같다(단순화 후보).
    /// </remarks>
    public interface IItemContainer
    {
        /// <summary>표시·저장용 키 ("queue", "heap" …). FacilityTypeKeys와는 다른 값이니 주의.</summary>
        string TypeKey { get; }
        /// <summary>들어 있는 물건 수.</summary>
        int Count { get; }
        /// <summary>최대 칸 수.</summary>
        int Capacity { get; }
        /// <summary>꽉 찼나. 꽉 차면 벨트에서 안 받는다(벨트가 막힘).</summary>
        bool IsFull { get; }

        /// <summary>
        /// 요청과 상관없이 자기 맨 앞만 내놓는 구조인가 (큐·스택·힙 = true).
        /// 이게 이 게임의 핵심 규칙: 큐에 "임박순" 주문이 오면, 맨 앞이 가장 임박한 게 아니어도 맨 앞을 내놓는다.
        /// </summary>
        bool ExposesFrontOnly { get; }

        /// <summary>순서 상관없이 전체 물건. 심판·통계·폐기 검사용.</summary>
        IEnumerable<Item> Items { get; }

        /// <summary>인스펙터용: 꺼내질 순서대로(구조마다 의미가 다름. 기본 창고는 빈 칸이 null로 들어 있음).</summary>
        IReadOnlyList<Item> GetDisplayOrder();

        /// <summary>넣기. 꽉 찼거나 null이면 false.</summary>
        bool TryInsert(Item item);

        /// <summary>주문을 보고 내놓을 후보와 걸리는 시간을 계산한다. 상태를 바꾸지 않는다(제안만).</summary>
        ContainerProposal Propose(IOrderRule rule, Order order, PickCostModel cost);

        /// <summary>그 물건을 실제로 꺼낸다(맨 앞이 아니어도 지정한 물건을 뺀다). 없으면 false.</summary>
        bool Take(Item item);

        /// <summary>조건에 맞는 물건을 모두 빼서 removed에 담고 개수를 돌려준다 (유통기한 폐기 등).</summary>
        int RemoveWhere(System.Predicate<Item> match, List<Item> removed);

        /// <summary>전부 빼서 removed에 담는다 (하루 끝 반송).</summary>
        void Clear(List<Item> removed);
    }
}
