using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 창고 타일. 벨트에서 물건을 받아 자료구조(IItemContainer)에 넣고, 상한 물건은 매 스텝 버린다.
    /// 꺼내는 건 창고가 아니라 옆에 붙은 출고구(OutboundFacility)가 한다.
    /// </summary>
    /// <remarks>
    /// 상속이 아니라 조합(composition):
    ///  큐 창고·힙 창고를 StorageFacility의 자식 클래스로 만들지 않고, 자료구조를 "갖고" 있게 했다.
    ///  이유: 벨트에서 받기·유통기한 폐기·반송 같은 타일 동작은 5종 전부 같고, 다른 건 자료구조뿐이라서.
    ///  → 새 창고 = 새 IItemContainer 클래스 하나 + FacilityFactory 등록 한 줄.
    /// </remarks>
    public sealed class StorageFacility : Facility, IItemReceiver
    {
        // 이번 스텝에 버려진 물건을 받는 임시 통. 재사용해서 매 스텝 new 안 함.
        private readonly List<Item> _buffer = new List<Item>();

        /// <summary>
        /// "상했나?" 검사 함수. Tick마다 <c>item =&gt; item.IsExpired(now)</c> 람다를 새로 만들면
        /// now를 붙잡는 클로저 객체가 매번 생긴다(창고 수 × 초당 20번). 그래서 생성자에서 한 번만 만들고,
        /// 기준 시각은 필드(_now)로 넘긴다. 람다는 _now 필드를 읽으니까 값이 바뀌어도 최신 값을 본다.
        /// </summary>
        private readonly System.Predicate<Item> _isExpired;
        private float _now;

        /// <param name="container">이 창고가 쓸 자료구조. FacilityFactory가 TypeKey에 맞게 넣어 준다.</param>
        public StorageFacility(FacilitySpec spec, IItemContainer container) : base(spec)
        {
            Container = container;
            _isExpired = item => item.IsExpired(_now);
        }

        /// <summary>안에 든 자료구조. 출고구·화면·심판이 이걸 통해 내용물을 본다.</summary>
        public IItemContainer Container { get; }

        /// <summary>벨트가 밀어 넣을 때. 어느 방향에서든 받는다. 꽉 차면 false → 벨트가 막힘.</summary>
        public bool TryAccept(Item item, Direction fromSide)
        {
            if (!Container.TryInsert(item)) return false;
            Ctx.Events.RaiseItemStored(item, this);
            return true;
        }

        /// <summary>매 스텝: 상한 물건 골라내서 버리고, 버린 개수만큼 Discarded 이벤트(만족도 감소).</summary>
        public override void Tick(float dt)
        {
            _buffer.Clear();
            _now = Ctx.Now;
            if (Container.RemoveWhere(_isExpired, _buffer) == 0) return;   // 대부분의 스텝은 여기서 끝
            foreach (var item in _buffer) Ctx.Events.RaiseItemDiscarded(item, this);
        }

        /// <summary>하루 끝: 내용물 전부 반송.</summary>
        public override void OnDayEnd(List<Item> leftovers) => Container.Clear(leftovers);
    }
}
