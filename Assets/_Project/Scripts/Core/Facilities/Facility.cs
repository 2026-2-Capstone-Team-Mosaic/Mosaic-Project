using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 격자 한 칸을 차지하는 모든 설비의 부모. MonoBehaviour가 아닌 일반 C# 클래스.
    /// 화면(3D 모델)은 Presentation의 FacilityView가 이벤트를 듣고 따로 그린다.
    /// </summary>
    /// <remarks>
    /// 로직과 화면을 나눈 이유:
    ///  1) 유니티 없이 테스트·시뮬레이션 가능 (밸런스 시뮬을 수백 번 돌릴 수 있음)
    ///  2) 그래픽을 갈아엎어도(다음 학기 그래픽 교체) 로직은 그대로
    ///  3) 배속·일시정지·다시하기가 "시뮬레이션 스텝"만 조절하면 끝남
    ///
    /// 상속 구조:
    ///  Facility
    ///   ├─ InboundFacility   (입고구: 물건을 앞으로 내보냄)
    ///   ├─ OutboundFacility  (출고구: 이웃 창고에서 주문대로 꺼냄)
    ///   ├─ StorageFacility   (창고: 안에 IItemContainer를 들고 있음)
    ///   └─ TransportFacility (운반 공통: 벨트 위 이동·간격·막힘)
    ///       ├─ BeltFacility, JunctionFacility
    ///       └─ TypeSorter, ConditionSorter, Splitter
    ///
    /// 수명 주기(누가 부르나):
    ///  설치: 생성자 → Attach → OnPlaced          (PlacementService)
    ///  하루: OnDayStart → Tick × N → OnDayEnd    (Simulation)
    ///  철거: OnRemoved                            (PlacementService)
    /// </remarks>
    public abstract class Facility
    {
        protected Facility(FacilitySpec spec)
        {
            Spec = spec;
        }

        /// <summary>이 설비의 데이터(가격, 용량, 이름…).</summary>
        public FacilitySpec Spec { get; }

        /// <summary>놓인 칸.</summary>
        public GridPos Position { get; private set; }

        /// <summary>바라보는 방향. 벨트라면 물건이 나가는 방향.</summary>
        public Direction Facing { get; private set; }
        public GridPos Size => Spec.SizeFor(Facing);

        public virtual GridPos EdgeCell(Direction side)
        {
            var size = Size;
            return Position + new GridPos(side == Direction.Right ? size.X - 1 : 0,
                side == Direction.Up ? size.Y - 1 : 0);
        }

        /// <summary>지은 날. 환불율 계산용. 맵 고정 설비는 0.</summary>
        public int BuiltOnDay { get; private set; }

        /// <summary>맵 데이터에서 붙인 이름 (출고구 "A"/"B" 등). 일반 설비는 빈 문자열.</summary>
        public string Tag { get; set; } = "";

        /// <summary>
        /// 공유 상태 가방(시계, 격자, 설정, 이벤트…). 생성자가 아니라 Attach에서 받는다.
        /// 이유: FacilityFactory는 Spec만 보고 new 하는데, 그때는 아직 SimContext를 모른다.
        /// </summary>
        protected SimContext Ctx { get; private set; }

        // 설치 직후 PlacementService가 부른다. internal이라 Core 밖에서는 못 부름.
        internal void Attach(SimContext ctx, GridPos position, Direction facing, int builtOnDay)
        {
            Ctx = ctx;
            Position = position;
            Facing = facing;
            BuiltOnDay = builtOnDay;
        }

        // 회전. PlacementService.TryRotate만 부른다.
        internal void Relocate(GridPos position) => Position = position;

        internal void SetFacing(Direction facing) => Facing = facing;

        // ── 수명 주기 훅 (자식은 필요한 것만 override) ──────────────

        /// <summary>격자에 등록된 직후 1번.</summary>
        public virtual void OnPlaced() { }

        /// <summary>철거될 때. 기본 동작은 "하루 끝처럼 물건 내놓기"와 같다.</summary>
        public virtual void OnRemoved(List<Item> leftovers) => OnDayEnd(leftovers);

        /// <summary>운영 시작 때 1번. 내부 카운터 초기화 등.</summary>
        public virtual void OnDayStart() { }

        /// <summary>하루 끝: 들고 있는 물건을 leftovers에 넘기고 비운다(반송).</summary>
        public virtual void OnDayEnd(List<Item> leftovers) { }

        /// <summary>고정 스텝마다. dt = BalanceSettings.TickSeconds.</summary>
        public virtual void Tick(float dt) { }

        // ── 이웃 도우미 ──────────────────────────────

        /// <summary>side 방향 바로 옆 칸의 설비. 없으면 null.</summary>
        protected Facility Neighbor(Direction side) => Ctx.Grid.Get(EdgeCell(side) + side.ToOffset());

        /// <summary>
        /// side 쪽 이웃에게 물건을 넘겨 본다. 이웃이 받을 수 있는 설비(IItemReceiver)이고 자리가 있으면 true.
        /// 받는 쪽 입장에선 반대편에서 들어오는 것이라 side.Opposite()를 넘긴다.
        ///  예) 내가 오른쪽으로 밀면, 오른쪽 이웃은 "왼쪽에서" 받는다.
        /// </summary>
        protected bool TryPush(Direction side, Item item)
        {
            return Neighbor(side) is IItemReceiver receiver && receiver.TryAccept(item, side.Opposite());
        }

        public override string ToString() => $"{Spec.Id}@{Position}";
    }

    /// <summary>
    /// 벨트 등에서 물건을 "받을 수 있는" 설비라는 표시(인터페이스).
    /// 부모 클래스가 아니라 인터페이스인 이유: 창고(StorageFacility)와 벨트(TransportFacility)는
    /// 부모가 다른데 둘 다 물건을 받는다. 이미 부모가 있는 클래스에 능력을 하나 더 붙이는 데는 인터페이스가 맞다.
    /// </summary>
    public interface IItemReceiver
    {
        /// <summary>받으면 true, 꽉 찼거나 그 방향으로는 안 받으면 false(보내는 쪽은 다음 스텝에 다시 시도).</summary>
        /// <param name="fromSide">이 설비 기준으로 물건이 들어오는 쪽.</param>
        bool TryAccept(Item item, Direction fromSide);
    }

    /// <summary>
    /// 플레이어가 값을 조정하는 설비(분류기 출구 방향, 조건 분류기 기준값 등).
    /// 재도전 때 설정까지 복원하려고 "이름 → 숫자" 사전으로 저장/복원한다(SessionSnapshot).
    /// 숫자 사전인 이유: 설비마다 설정 종류가 달라도 같은 형식으로 저장할 수 있어서(나중에 JSON 저장도 쉬움).
    /// </summary>
    public interface IConfigurableFacility
    {
        /// <summary>내 설정을 into에 적는다. 예: into["threshold"] = 60.</summary>
        void WriteSettings(Dictionary<string, float> into);
        /// <summary>from에서 설정을 읽어 내 값에 반영. 키가 없으면 기존 값 유지.</summary>
        void ReadSettings(IReadOnlyDictionary<string, float> from);
    }
}
