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
        NotEnoughMoney,  // 돈 부족
        NotRemovable,    // 철거·회전 불가 설비 (회전 불가도 지금은 이 값을 같이 씀)
        Empty,           // 철거·회전하려는 칸이 비어 있음
        InvalidConnection,
    }

    /// <summary>
    /// 설치·철거·회전 "규칙"을 한 곳에 모은 서비스: 정비 단계인가, 해금됐나, 돈 있나, 환불은 얼마인가.
    /// </summary>
    /// <remarks>
    /// UI·입력(BuildInputController)은 "여기 설치해 줘"만 요청하고 규칙은 모른다.
    /// → 규칙이 바뀌어도(예: 특정 칸엔 창고만) 여기만 고치면 되고 UI 코드는 그대로.
    /// 실제로 격자에 넣고 빼는 건 GridMap, 돈 계산은 EconomyService에 맡긴다.
    ///
    /// 설치 경로가 3개인 이유:
    ///  - TryBuild      : 플레이어 설치. 모든 검사 + 돈 차감.
    ///  - PlaceFixed    : 맵 고정 설비(입고·출고구). 검사·돈 없음.
    ///  - PlaceRestored : 재도전 복원. 검사·돈 없음, 원래 지은 날짜 유지(환불율 때문에).
    ///  셋 다 결국 PlaceInternal 하나로 모인다.
    /// </remarks>
    public sealed partial class PlacementService
    {
        private readonly SimContext _ctx;
        private readonly FacilityFactory _factory;
        private readonly EconomyService _economy;

        // 지금 지을 수 있는 설비 Id들. 매일 GameSession이 1일~오늘까지 해금분을 모아 SetUnlocked로 넣는다.
        private readonly HashSet<string> _unlocked = new HashSet<string>();

        // 철거할 때 설비가 내놓는 물건을 받는 임시 통(정비 중엔 보통 비어 있다). 재사용해서 가비지 방지.
        private readonly List<Item> _scratch = new List<Item>();

        public PlacementService(SimContext ctx, FacilityFactory factory, EconomyService economy, bool freeBuild = false)
        {
            _ctx = ctx;
            _factory = factory;
            _economy = economy;
            FreeBuild = freeBuild;
            Conveyors = new ConveyorConnectionService(ctx.Grid, ctx.Events);
        }

        public ConveyorConnectionService Conveyors { get; }
        private bool FreeBuild { get; }
        private int Cost(FacilitySpec spec) => FreeBuild ? 0 : spec.BuildCost;

        /// <summary>정비 단계에서만 true. BuildPhase가 Enter/Exit에서 켜고 끈다.</summary>
        public bool IsBuildAllowed
        {
            get => _buildAllowed;
            set
            {
                if (!value) ClearHistory();
                _buildAllowed = value;
            }
        }
        private bool _buildAllowed;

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
        public BuildCheck CanBuild(FacilitySpec spec, GridPos pos, Direction facing = Direction.Up)
            => CheckBuild(spec, pos, facing, out _, out _);

        private BuildCheck CheckBuild(FacilitySpec spec, GridPos pos, Direction facing,
            out BeltFacility replaced, out float refund)
        {
            replaced = null;
            refund = 0f;
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;

            // 분배기는 같은 한 칸을 차지하는 벨트만 교체할 수 있다. 미리보기에서도 차액으로 판정한다.
            var size = spec.SizeFor(facing);
            if (spec.TypeKey == FacilityTypeKeys.Splitter && size == new GridPos(1, 1)
                && _ctx.Grid.Get(pos) is BeltFacility belt && belt.Size == size)
            {
                if (!belt.Spec.Removable) return BuildCheck.NotRemovable;
                replaced = belt;
                refund = GetRefund(belt);
            }
            var check = _ctx.Grid.CheckArea(pos, size, replaced);
            if (check != BuildCheck.Ok) return check;
            if (!spec.PlayerBuildable || !_unlocked.Contains(spec.Id)) return BuildCheck.Locked;
            if (!_economy.CanAfford(Cost(spec) - refund)) return BuildCheck.NotEnoughMoney;
            return BuildCheck.Ok;
        }

        /// <summary>플레이어 설치. 검사 통과하면 돈 빼고 설치. 실패하면 facility = null.</summary>
        public BuildCheck TryBuild(FacilitySpec spec, GridPos pos, Direction facing, out Facility facility)
            => TryBuildInternal(spec, pos, facing, null, null, out facility);

        public BuildCheck TryBuildConveyor(FacilitySpec spec, ConveyorPlacementCandidate candidate, out Facility facility)
            => TryBuildInternal(spec, candidate.Position, candidate.Flow.OutputSide, candidate, null, out facility);

        public BuildCheck TryBuildConveyorPath(FacilitySpec spec, GridPos pos, Direction facing, GridPos? previous)
        {
            var check = CanBuild(spec, pos, facing);
            if (check != BuildCheck.Ok) return check;
            if (!Conveyors.TryPredictPath(pos, facing, previous, out var candidate)) return BuildCheck.InvalidConnection;
            // 입고구는 실제 벨트 링크를 저장하지 않는다. 첫 벨트의 입력 방향에만 반영한다.
            GridPos? previousBelt = previous.HasValue && Conveyors.TryGetInboundOutlet(previous.Value, out _) ? null : previous;
            return TryBuildInternal(spec, pos, candidate.Flow.OutputSide, candidate, previousBelt, out _);
        }

        internal void ConnectNewBelts()
        {
            if (_before == null) return;
            foreach (var facility in _ctx.Grid.Facilities)
                if (facility is BeltFacility && !_before.Cells.ContainsKey(facility.Position))
                    Conveyors.LinkMatchingPorts(facility.Position);
            Conveyors.PublishChanges();
        }

        internal BuildCheck TryRemoveMatching(GridPos position, ref string typeKey)
        {
            var facility = _ctx.Grid.Get(position);
            if (facility == null || (typeKey != null && facility.Spec.TypeKey != typeKey))
                return BuildCheck.Empty;
            var result = TryDemolish(position, out _);
            if (result == BuildCheck.Ok) typeKey = facility.Spec.TypeKey;
            return result;
        }

        internal PlacementCheck TryDragStep(FacilitySpec spec, GridPos position, Direction direction,
            GridPos? previous, Direction? entry, out Dictionary<GridPos, ConveyorConnectionService.DragTile?> undo)
        {
            undo = null;
            if (!IsBuildAllowed) return PlacementCheck.NotBuildPhase;
            if (!spec.PlayerBuildable || !IsUnlocked(spec)) return PlacementCheck.Locked;
            var existing = _ctx.Grid.Get(position);
            if (existing is InboundFacility && !previous.HasValue && Conveyors.TryGetInboundOutlet(position, out _))
                return PlacementCheck.Ok;
            if (existing != null && existing is not BeltFacility) return PlacementCheck.Occupied;
            if (existing == null)
            {
                var check = CanBuild(spec, position);
                if (check != BuildCheck.Ok) return GridPlacementStroke.ToStrokeResult(check);
            }

            var result = Conveyors.PlanDragStep(position, direction, previous, entry, out var changes, out undo);
            if (result != PlacementCheck.Ok || undo == null) return result;
            BeltFacility created = null;
            if (existing == null)
            {
                created = _factory.Create(spec) as BeltFacility;
                if (created == null) return PlacementCheck.InvalidTileType;
                if (!_economy.TrySpend(Cost(spec), $"설치: {spec.DisplayName}")) return PlacementCheck.NotEnoughMoney;
            }

            foreach (var cell in undo.Keys)
                if (changes[cell] is ConveyorConnectionService.DragTile tile && _ctx.Grid.Get(cell) is BeltFacility belt)
                    UpdateBelt(belt, tile);

            if (created != null)
            {
                var tile = changes[position].Value;
                PlaceInternal(created, position, tile.Flow.OutputSide, Today, "", restoredFlow: tile.Flow,
                    restoredConnections: tile.Links, explicitPlacement: true);
            }
            else Conveyors.PublishChanges();
            return PlacementCheck.Ok;
        }

        private void UpdateBelt(BeltFacility belt, ConveyorConnectionService.DragTile tile)
        {
            belt.SetFacing(tile.Flow.OutputSide);
            Conveyors.SetDragTile(belt.Position, tile.Flow, tile.Links, tile.Crossing);
        }

        internal void UndoDragStep(Dictionary<GridPos, ConveyorConnectionService.DragTile?> undo)
        {
            BeltFacility added = null;
            foreach (var change in undo)
            {
                var belt = (BeltFacility)_ctx.Grid.Get(change.Key);
                if (change.Value is ConveyorConnectionService.DragTile before) UpdateBelt(belt, before);
                else added = belt;
            }
            if (added == null)
            {
                Conveyors.PublishChanges();
                return;
            }
            // The original neighbor links have already been restored.
            Conveyors.SetDragTile(added.Position, null, ConveyorConnections.None, null);
            int refund = Cost(added.Spec);
            RemoveInternal(added, refund);
            _economy.Earn(refund, $"설치 되짚기: {added.Spec.DisplayName}");
        }

        public BuildCheck TryConnectConveyors(GridPos from, GridPos to)
        {
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            if (!Conveyors.TryConnectPath(from, to)) return BuildCheck.InvalidConnection;
            Conveyors.PublishChanges();
            return BuildCheck.Ok;
        }

        private BuildCheck TryBuildInternal(FacilitySpec spec, GridPos pos, Direction facing,
            ConveyorPlacementCandidate? candidate, GridPos? previous, out Facility facility)
        {
            facility = null;
            var check = CheckBuild(spec, pos, facing, out var replaced, out float refund);
            if (check != BuildCheck.Ok) return check;
            if (candidate.HasValue && !previous.HasValue && !Conveyors.IsCandidateValid(candidate.Value))
                return BuildCheck.InvalidConnection;

            var created = _factory.Create(spec);
            if (candidate.HasValue && !(created is BeltFacility)) return BuildCheck.InvalidConnection;
            float charge = Cost(spec) - refund;
            if (!_economy.TrySpend(charge, $"설치: {spec.DisplayName}")) return BuildCheck.NotEnoughMoney;
            if (replaced != null)
            {
                RemoveInternal(replaced, refund);
                if (charge < 0f) _economy.Earn(-charge, $"교체 환불: {replaced.Spec.DisplayName}");
            }
            facility = PlaceInternal(created, pos, facing, Today, "", candidate, previous);
            return BuildCheck.Ok;
        }

        /// <summary>맵 고정 설비(입고구·출고구) 배치. 돈·해금·단계 검사 없음. 지은 날 = InitialLayoutDay.</summary>
        public Facility PlaceFixed(FacilitySpec spec, GridPos pos, Direction facing, string tag)
            => PlaceInternal(_factory.Create(spec), pos, facing, InitialLayoutDay, tag);

        /// <summary>
        /// 맵 초기 배치(고정 설비·시작 배치)가 "지은 날"로 갖는 값. 실제 Day는 1부터라 겹치지 않는다.
        /// 시작 배치 철거 환불을 따로 계산할 때 이 값으로 알아본다(GetRefund).
        /// </summary>
        public const int InitialLayoutDay = 0;

        /// <summary>
        /// 시작 배치(MapLayout.Starting) 하나 놓기. 돈·해금·단계 검사 없음, 지은 날 = InitialLayoutDay.
        /// 벨트끼리 연결은 다 놓은 뒤 LinkStartingBelts로 한 번에 한다(놓는 순서와 상관없게).
        /// </summary>
        public Facility PlaceStarting(FacilitySpec spec, GridPos pos, Direction facing, IReadOnlyDictionary<string, float> settings)
        {
            var facility = PlaceInternal(_factory.Create(spec), pos, facing, InitialLayoutDay, "");
            if (settings != null && settings.Count > 0 && facility is IConfigurableFacility configurable)
            {
                configurable.ReadSettings(settings);
                _ctx.Events.RaiseFacilityChanged(facility);   // 화면이 바뀐 설정을 다시 읽게
            }
            return facility;
        }

        /// <summary>
        /// 시작 배치 벨트 연결: 각 벨트가 바라보는 칸에 벨트가 있으면 플레이어가 드래그로 이은 것과 같은 연결을 만든다.
        /// 그래야 꺾이는 칸이 곡선으로 그려지고, 나중에 플레이어가 이어 붙여도 같은 규칙으로 동작한다.
        /// </summary>
        public void LinkStartingBelts(IEnumerable<GridPos> beltPositions)
        {
            foreach (var pos in beltPositions)
            {
                if (!(_ctx.Grid.Get(pos) is BeltFacility belt)) continue;
                var next = pos + belt.Facing.ToOffset();
                if (_ctx.Grid.Get(next) is BeltFacility) Conveyors.TryConnectPath(pos, next);
            }
            Conveyors.PublishChanges();
        }

        /// <summary>스냅샷 복원용. 돈 검사 없이 원래 지은 날짜 그대로 놓는다.</summary>
        internal Facility PlaceRestored(FacilitySpec spec, GridPos pos, Direction facing, int builtOnDay, string tag,
            ConveyorFlow? flow, ConveyorConnections connections, bool explicitPlacement, ConveyorFlow? crossing = null)
            => PlaceInternal(_factory.Create(spec), pos, facing, builtOnDay, tag, restoredFlow: flow,
                restoredConnections: connections, explicitPlacement: explicitPlacement, crossing: crossing);

        /// <summary>
        /// 철거하면 돌려받을 돈. 오늘 지은 건 RefundSameDay(기본 100%), 예전에 지은 건 RefundOtherDay(기본 50%).
        /// 당일 100%인 이유: 정비 중 실수로 놓은 걸 부담 없이 되돌릴 수 있게.
        /// 시작 배치(지은 날 = InitialLayoutDay)는 RefundStarting(기본 0%) — 공짜로 받은 걸 팔아 돈 버는 걸 막는다.
        /// </summary>
        public float GetRefund(Facility facility)
        {
            float ratio = facility.BuiltOnDay == InitialLayoutDay ? _ctx.Settings.RefundStarting
                : facility.BuiltOnDay == Today
                ? _ctx.Settings.RefundSameDay
                : _ctx.Settings.RefundOtherDay;
            return Cost(facility.Spec) * ratio;
        }

        /// <summary>철거. 성공하면 refund에 환불액.</summary>
        public BuildCheck TryDemolish(GridPos pos, out float refund)
        {
            refund = 0f;
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            var facility = _ctx.Grid.Get(pos);
            if (facility == null) return BuildCheck.Empty;
            if (!facility.Spec.Removable) return BuildCheck.NotRemovable;

            refund = GetRefund(facility);
            RemoveInternal(facility, refund);
            _economy.Earn(refund, $"철거 환불: {facility.Spec.DisplayName}");
            return BuildCheck.Ok;
        }

        /// <summary>회전. 설비를 지웠다 다시 짓지 않고 방향만 바꾼 뒤 FacilityChanged 이벤트로 화면 갱신.</summary>
        public BuildCheck TryRotate(GridPos pos, bool clockwise = true)
        {
            if (!IsBuildAllowed) return BuildCheck.NotBuildPhase;
            var facility = _ctx.Grid.Get(pos);
            if (facility == null) return BuildCheck.Empty;
            if (facility is InboundFacility || facility is OutboundFacility) return BuildCheck.InvalidConnection;
            if (!facility.Spec.Rotatable) return BuildCheck.NotRemovable;

            if (facility is BeltFacility connected && connected.Connections != ConveyorConnections.None)
                return BuildCheck.InvalidConnection;

            var next = clockwise ? facility.Facing.RotateCW() : facility.Facing.RotateCCW();
            var check = _ctx.Grid.TryRotate(facility, next);
            if (check != BuildCheck.Ok) return check;
            if (facility is BeltFacility)
            {
                Conveyors.HandleRotated(pos, facility.Facing);
                Conveyors.LinkMatchingPorts(pos);
                Conveyors.PublishChanges();
            }
            _ctx.Events.RaiseFacilityChanged(facility);
            return BuildCheck.Ok;
        }

        internal void MoveDock(Facility dock, GridPos target, FacilitySpec beltSpec)
        {
            var outlet = dock.EdgeCell(Direction.Right);
            var receiver = _ctx.Grid.Get(outlet + Direction.Right.ToOffset());
            _ctx.Grid.MoveDock(dock, target);
            _ctx.Events.RaiseFacilityChanged(dock);
            if (dock is not InboundFacility || receiver is not IItemReceiver) return;

            // Preserve a live input without connecting an unrelated belt facing the dock.
            if (receiver is BeltFacility next)
            {
                if (next.Flow.GetPort(Direction.Left) != ConveyorPortState.In &&
                    next.CrossingFlow?.InputSide != Direction.Left) return;
                beltSpec = next.Spec;
                Conveyors.SetDragTile(next.Position, next.Flow,
                    next.Connections | ConveyorConnections.Left, next.CrossingFlow);
            }
            if (beltSpec == null) return;
            int first = dock.EdgeCell(Direction.Right).X + 1;
            for (int x = first; x <= outlet.X; x++)
            {
                var links = ConveyorConnections.None;
                if (x > first) links |= ConveyorConnections.Left;
                if (x < outlet.X || receiver is BeltFacility) links |= ConveyorConnections.Right;
                PlaceInternal(_factory.Create(beltSpec), new GridPos(x, target.Y), Direction.Right, Today, "",
                    restoredConnections: links, explicitPlacement: true);
            }
        }

        /// <summary>전부 치우기(새 게임, 스냅샷 복원 직전). 환불 없음, 정비단계 검사 없음.</summary>
        internal void ClearAll()
        {
            ClearHistory();
            // 원본 목록을 돌면서 지우면 "순회 중 컬렉션 변경" 예외가 나서 복사본을 돈다.
            var all = new List<Facility>(_ctx.Grid.Facilities);
            foreach (var f in all) RemoveInternal(f, 0f);
        }

        // 실제 설치 순서: 만들기 → SimContext·위치 연결 → 격자에 등록 → 설비에 알림 → 이벤트(화면이 모델 생성).
        private Facility PlaceInternal(Facility facility, GridPos pos, Direction facing, int builtOnDay, string tag,
            ConveyorPlacementCandidate? candidate = null, GridPos? previous = null, ConveyorFlow? restoredFlow = null,
            ConveyorConnections restoredConnections = ConveyorConnections.None, bool explicitPlacement = false, ConveyorFlow? crossing = null)
        {
            facility.Attach(_ctx, pos, facing, builtOnDay);
            facility.Tag = tag ?? "";
            _ctx.Grid.Add(facility);
            if (facility is BeltFacility belt)
            {
                belt.BindConnections(Conveyors, candidate.HasValue || explicitPlacement);
                if (previous.HasValue)
                    Conveyors.HandlePlaced(new GridPlacement(pos, facing, GridTileIds.Conveyor), previous, false);
                else if (candidate.HasValue)
                    Conveyors.HandlePlacedCandidate(new GridPlacement(pos, facing, GridTileIds.Conveyor), candidate.Value);
                else
                    Conveyors.SetDragTile(pos, restoredFlow ?? ConveyorFlow.Straight(facing), restoredConnections, crossing);
            }
            facility.OnPlaced();
            _ctx.Events.RaiseFacilityPlaced(facility);
            Conveyors.PublishChanges();
            return facility;
        }

        // 실제 철거 순서: 설비에 알림(들고 있던 물건 내놓기) → 격자에서 빼기 → 이벤트(화면이 모델 제거).
        private void RemoveInternal(Facility facility, float refund)
        {
            _scratch.Clear();
            facility.OnRemoved(_scratch);   // 내놓은 물건은 버린다(정비 중이라 원래 거의 없음)
            _ctx.Grid.Remove(facility);
            if (facility is BeltFacility) Conveyors.HandleRemoved(facility.Position);
            _ctx.Events.RaiseFacilityRemoved(facility, refund);
            Conveyors.PublishChanges();
        }
    }
}
