// ───────────────────────────────────────────────────────────────
// [2~3단계 버전] 돈 없이 설치·철거·회전한다. (아직 돈 시스템이 없음)
//  4단계: 설치비 차감, 철거 환불(오늘 지은 건 전액, 전에 지은 건 절반) 추가(완성본)
// ───────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 설치·철거·회전 요청의 결과. Ok가 아니면 UI가 이 값을 보고 이유를 띄운다(UiText에 문구).
    /// bool 대신 enum인 이유: "왜 안 되는지"를 화면에 알려 줘야 해서.
    /// </summary>
    public enum BuildCheck
    {
        Ok,
        NotBuildPhase,   // 정비 단계가 아님
        OutOfBounds,     // 맵 밖
        Blocked,         // 벽
        Occupied,        // 이미 설비가 있음
        Locked,          // 아직 해금 안 됨 (또는 플레이어가 지을 수 없는 설비)
        NotEnoughMoney,  // 돈 부족 (4단계부터 사용)
        NotRemovable,    // 철거·회전 불가 설비 (회전 불가도 지금은 이 값을 같이 씀)
        Empty,           // 철거·회전하려는 칸이 비어 있음
    }

    /// <summary>
    /// 설치·철거·회전 "규칙"을 한 곳에 모은 서비스: 정비 단계인가, 해금됐나. (4단계: 돈·환불 추가)
    /// </summary>
    /// <remarks>
    /// UI·입력(BuildInputController)은 "여기 설치해 줘"만 요청하고 규칙은 모른다.
    /// → 규칙이 바뀌어도(예: 특정 칸엔 창고만) 여기만 고치면 되고 UI 코드는 그대로.
    /// 실제로 격자에 넣고 빼는 건 GridMap에 맡긴다.
    ///
    /// 설치 경로가 2개인 이유:
    ///  - TryBuild   : 플레이어 설치. 모든 검사.
    ///  - PlaceFixed : 맵 고정 설비(입고·출고구). 검사 없음.
    ///  둘 다 결국 PlaceInternal 하나로 모인다. (4단계: 재도전 복원용 PlaceRestored 추가)
    /// </remarks>
    public sealed class PlacementService
    {
        private readonly SimContext _ctx;
        private readonly FacilityFactory _factory;

        // 지금 지을 수 있는 설비 Id들. 매일 GameSession이 1일~오늘까지 해금분을 모아 SetUnlocked로 넣는다.
        private readonly HashSet<string> _unlocked = new HashSet<string>();

        // 철거할 때 설비가 내놓는 물건을 받는 임시 통(정비 중엔 보통 비어 있다). 재사용해서 가비지 방지.
        private readonly List<Item> _scratch = new List<Item>();

        public PlacementService(SimContext ctx, FacilityFactory factory)
        {
            _ctx = ctx;
            _factory = factory;
        }

        /// <summary>정비 단계에서만 true. BuildPhase가 Enter/Exit에서 켜고 끈다.</summary>
        public bool IsBuildAllowed { get; set; }

        /// <summary>해금된 설비 Id 목록. 툴바가 버튼 활성화에 쓴다.</summary>
        public IReadOnlyCollection<string> Unlocked => _unlocked;

        private int Today => _ctx.Day?.Number ?? 0;

        /// <summary>해금 목록 통째로 교체.</summary>
        public void SetUnlocked(IEnumerable<string> ids)
        {
            _unlocked.Clear();
            foreach (var id in ids) _unlocked.Add(id);
        }

        /// <summary>열렸나. 플레이어가 못 짓는 설비(입고·출고구)는 "잠김" 표시가 안 뜨게 항상 true.</summary>
        public bool IsUnlocked(FacilitySpec spec) => !spec.PlayerBuildable || _unlocked.Contains(spec.Id);

        /// <summary>
        /// 지을 수 있나 검사만(실제로 짓진 않음). 마우스를 올렸을 때 초록/빨강 미리보기에도 쓴다.
        /// 검사 순서 = 화면에 보여 줄 이유의 우선순위.
        /// </summary>
        public BuildCheck CanBuild(FacilitySpec spec, GridPos pos)
        {
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            if (!_ctx.Grid.IsInside(pos)) return BuildCheck.OutOfBounds;
            if (_ctx.Grid.IsBlocked(pos)) return BuildCheck.Blocked;
            if (_ctx.Grid.Get(pos) != null) return BuildCheck.Occupied;
            if (!spec.PlayerBuildable || !_unlocked.Contains(spec.Id)) return BuildCheck.Locked;
            return BuildCheck.Ok;
        }

        /// <summary>플레이어 설치. 검사 통과하면 설치. 실패하면 facility = null. (4단계: 돈 차감 추가)</summary>
        public BuildCheck TryBuild(FacilitySpec spec, GridPos pos, Direction facing, out Facility facility)
        {
            facility = null;
            var check = CanBuild(spec, pos);
            if (check != BuildCheck.Ok) return check;

            facility = PlaceInternal(spec, pos, facing, Today, "");
            return BuildCheck.Ok;
        }

        /// <summary>맵 고정 설비(입고구·출고구) 배치. 해금·단계 검사 없음. 지은 날 = 0.</summary>
        public Facility PlaceFixed(FacilitySpec spec, GridPos pos, Direction facing, string tag)
            => PlaceInternal(spec, pos, facing, 0, tag);

        /// <summary>철거. 2~3단계에선 돈이 없어서 refund는 항상 0.</summary>
        public BuildCheck TryDemolish(GridPos pos, out float refund)
        {
            refund = 0f;
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            var facility = _ctx.Grid.Get(pos);
            if (facility == null) return BuildCheck.Empty;
            if (!facility.Spec.Removable) return BuildCheck.NotRemovable;

            RemoveInternal(facility, 0f);
            return BuildCheck.Ok;
        }

        /// <summary>회전. 설비를 지웠다 다시 짓지 않고 방향만 바꾼 뒤 FacilityChanged 이벤트로 화면 갱신.</summary>
        public BuildCheck TryRotate(GridPos pos, bool clockwise = true)
        {
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            var facility = _ctx.Grid.Get(pos);
            if (facility == null) return BuildCheck.Empty;
            if (!facility.Spec.Rotatable) return BuildCheck.NotRemovable;

            facility.SetFacing(clockwise ? facility.Facing.RotateCW() : facility.Facing.RotateCCW());
            _ctx.Events.RaiseFacilityChanged(facility);
            return BuildCheck.Ok;
        }

        /// <summary>전부 치우기(새 게임 시작 직전). 정비단계 검사 없음.</summary>
        internal void ClearAll()
        {
            // 원본 목록을 돌면서 지우면 "순회 중 컬렉션 변경" 예외가 나서 복사본을 돈다.
            var all = new List<Facility>(_ctx.Grid.Facilities);
            foreach (var f in all) RemoveInternal(f, 0f);
        }

        // 실제 설치 순서: 만들기 → SimContext·위치 연결 → 격자에 등록 → 설비에 알림 → 이벤트(화면이 모델 생성).
        private Facility PlaceInternal(FacilitySpec spec, GridPos pos, Direction facing, int builtOnDay, string tag)
        {
            var facility = _factory.Create(spec);
            facility.Attach(_ctx, pos, facing, builtOnDay);
            facility.Tag = tag ?? "";
            _ctx.Grid.Add(facility);
            facility.OnPlaced();
            _ctx.Events.RaiseFacilityPlaced(facility);
            return facility;
        }

        // 실제 철거 순서: 설비에 알림(들고 있던 물건 내놓기) → 격자에서 빼기 → 이벤트(화면이 모델 제거).
        private void RemoveInternal(Facility facility, float refund)
        {
            _scratch.Clear();
            facility.OnRemoved(_scratch);   // 내놓은 물건은 버린다(정비 중이라 원래 거의 없음)
            _ctx.Grid.Remove(facility);
            _ctx.Events.RaiseFacilityRemoved(facility, refund);
        }
    }
}
