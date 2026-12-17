using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 입고구(맵 고정). 입고 일정(InboundScheduler)이 넣어 준 물건을 대기열에 세웠다가,
    /// 바라보는 방향의 이웃(보통 벨트)이 받아 줄 때마다 하나씩 내보낸다.
    /// 대기열이 꽉 찬 상태에서 또 물건이 오면 입고 거부 → 만족도 감소(ItemRejected 이벤트).
    /// </summary>
    /// <remarks>
    /// 게임적 의미: 입고구 앞을 막아 두거나 벨트가 밀리면 물건이 쌓이다 거부된다.
    /// "입고 속도 &gt; 처리 속도"일 때 생기는 문제를 플레이어가 눈으로 보게 하는 장치.
    /// </remarks>
    public sealed class InboundFacility : Facility
    {
        // 내보내기 기다리는 물건들. 먼저 온 것부터 나간다(큐).
        private readonly Queue<Item> _waiting = new Queue<Item>();

        public InboundFacility(FacilitySpec spec) : base(spec) { }

        /// <summary>대기 중인 물건 수. InboundFacilityView가 "대기 2/3"으로 표시.</summary>
        public int WaitingCount => _waiting.Count;

        /// <summary>대기열 최대 크기. 에셋 Capacity가 0이면 3.</summary>
        public int MaxWaiting => Spec.Capacity > 0 ? Spec.Capacity : 3;
        internal bool HasSpace => _waiting.Count < MaxWaiting;

        /// <summary>대기 물건 목록(읽기용). 지금 화면은 개수만 쓰지만, 대기 물건을 그리고 싶을 때 쓰라고 열어 둠.</summary>
        public IEnumerable<Item> Waiting => _waiting;

        /// <summary>입고 일정(InboundScheduler)이 호출한다. 자리가 없으면 거부 이벤트, 있으면 대기열에.</summary>
        public void Deliver(Item item)
        {
            if (!HasSpace)
            {
                Ctx.Events.RaiseItemRejected(item, this);   // → SatisfactionService가 감점
                return;
            }
            _waiting.Enqueue(item);
            Ctx.Events.RaiseItemSpawned(item, this);        // → 화면이 물건 모델 생성
        }

        /// <summary>매 스텝: 맨 앞 물건을 앞 칸에 밀어 보고, 받아 주면 대기열에서 뺀다. 한 스텝에 최대 1개.</summary>
        public override void Tick(float dt)
        {
            // Peek(보기만) → 성공하면 Dequeue(빼기). 실패하면 그대로 두고 다음 스텝에 재시도.
            if (_waiting.Count > 0 && TryPush(Facing, _waiting.Peek())) _waiting.Dequeue();
        }

        /// <summary>하루 끝: 못 내보낸 물건은 반송.</summary>
        public override void OnDayEnd(List<Item> leftovers)
        {
            leftovers?.AddRange(_waiting);
            _waiting.Clear();
        }
    }
}
