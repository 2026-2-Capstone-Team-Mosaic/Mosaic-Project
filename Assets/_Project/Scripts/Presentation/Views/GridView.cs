using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 격자 좌표 ↔ 월드 좌표 변환과 설비 뷰(3D 모델) 생성/삭제 담당.
    /// </summary>
    /// <remarks>
    /// 3D 기준: 격자는 바닥(XZ 평면)에 깔린다.
    ///   GridPos.X → 월드 X,  GridPos.Y → 월드 Z,  높이는 월드 Y.
    ///   Direction.Up = 월드 +Z(앞), Right = +X.
    ///   격자 (0,0) 칸의 왼쪽 아래 모서리 = 이 오브젝트의 위치(transform.position).
    /// 좌표 규칙이 바뀌면 이 파일만 고치면 된다(다른 뷰는 전부 여기 함수를 쓴다).
    ///
    /// Core 이벤트(설치/철거/변경)를 듣고 뷰를 맞춘다 → 로직은 화면을 몰라도 화면이 따라온다.
    ///  FacilityPlaced  → 프리팹 생성(Spawn)
    ///  FacilityRemoved → 삭제(Despawn)
    ///  FacilityChanged → 회전 반영
    /// </remarks>
    public sealed class GridView : MonoBehaviour, ISessionView
    {
        [Tooltip("한 칸의 월드 크기(유닛). 프리팹도 이 크기에 맞춰 만들 것")]
        [SerializeField] private float cellSize = 1f;
        [Tooltip("벨트 위 물건이 놓이는 높이")]
        [SerializeField] private float itemHeight = 0.3f;
        [Tooltip("생성된 설비 모델을 넣을 부모. 비우면 이 오브젝트 아래")]
        [SerializeField] private Transform facilityRoot;
        [Tooltip("물건 모델 풀(재사용)")]
        [SerializeField] private ItemViewPool itemPool;
        [Tooltip("물건 색·모양 표시 규칙 에셋")]
        [SerializeField] private ItemVisualStyle itemStyle;
        [SerializeField] private GameObject robotModel;
        internal GameObject RobotModel => robotModel;

        // Core 설비 → 화면 모델. 철거·회전 이벤트가 오면 여기서 찾는다.
        private readonly Dictionary<Facility, FacilityView> _views = new Dictionary<Facility, FacilityView>();
        // 회전하거나 이동한 설비의 예전 자리에도 벨트 끝판을 다시 표시해야 한다.
        private readonly Dictionary<Facility, (GridPos position, GridPos size)> _portAreas = new();
        private ViewContext _ctx;
        private WarehouseEnvironmentView _environment;
        // 운반 로봇 그림: Core 로봇 한 대당 하나. 출고구가 늘거나 줄면 LateUpdate에서 맞춘다.
        private readonly Dictionary<TransportRobot, TransportRobotView> _robots = new Dictionary<TransportRobot, TransportRobotView>();
        private readonly List<TransportRobot> _goneRobots = new List<TransportRobot>();   // 매 프레임 new 안 하게 재사용

        public float CellSize => cellSize;
        public float ItemHeight => itemHeight;
        public ItemViewPool ItemPool => itemPool;
        public ItemVisualStyle ItemStyle => itemStyle;
        public ViewContext Context => _ctx;

        // 벨트 위 물건 화면 보간 기록(물건 기준이라 칸을 넘어가도 이어진다). 칸 뷰들이 같이 쓴다.
        private readonly ItemMotionSmoother _itemMotion = new ItemMotionSmoother();

        /// <summary>
        /// 시뮬레이션 위치(target)를 화면용으로 부드럽게. 1초에 20번만 움직이는 위치를 프레임마다 이어 그린다.
        /// 게임 시작 전(_ctx 없음)이면 그대로.
        /// </summary>
        public Vector3 SmoothItemPosition(Item item, Vector3 target)
        {
            if (_ctx == null || _ctx.Runner == null) return target;
            return _itemMotion.Smooth(item, target, _ctx.Session.Simulation.Now,
                _ctx.Session.Settings.TickSeconds, _ctx.Runner.StepFraction, cellSize);
        }

        // 게임 시작 전(에디터 기즈모)에도 격자를 그릴 수 있게 기본값 16×10.
        public int Width => _ctx != null ? _ctx.Session.Grid.Width : 16;
        public int Height => _ctx != null ? _ctx.Session.Grid.Height : 10;

        /// <summary>격자 전체의 가운데 (카메라가 처음 바라볼 곳).</summary>
        public Vector3 Center => (OwnedMin + OwnedMax) * 0.5f;
        private Vector3 Offset(GridPos p) => new Vector3(p.X, 0f, p.Y) * cellSize;
        private Vector3 Origin => _ctx == null ? transform.position : transform.position - Offset(_ctx.Session.Expansion.Start);
        public Vector3 OwnedMin => _ctx == null ? Origin : Origin + Offset(_ctx.Session.Expansion.Min);
        public Vector3 OwnedMax => Origin + Offset(_ctx == null ? new GridPos(Width, Height) : _ctx.Session.Expansion.MaxExclusive);

        public void Bind(ViewContext context)
        {
            _ctx = context;
            if (TryGetComponent(out _environment)) _environment.Bind(this);
            if (facilityRoot == null) facilityRoot = transform;
            // 이름 있는 메서드로 구독 → Unbind에서 똑같이 -= 가능
            context.Events.FacilityPlaced += Spawn;
            context.Events.FacilityRemoved += OnFacilityRemoved;
            context.Events.FacilityChanged += OnFacilityChanged;
            context.Events.OnConveyorConnectionsChanged += OnConveyorChanged;
        }

        public void Unbind()
        {
            if (_environment) _environment.Unbind();
            foreach (var view in _robots.Values) view.Dispose();
            _robots.Clear();
            if (_ctx != null)
            {
                _ctx.Events.FacilityPlaced -= Spawn;
                _ctx.Events.FacilityRemoved -= OnFacilityRemoved;
                _ctx.Events.FacilityChanged -= OnFacilityChanged;
                _ctx.Events.OnConveyorConnectionsChanged -= OnConveyorChanged;
            }
            foreach (var view in _views.Values)
                if (view != null) Destroy(view.gameObject);   // 씬 종료 중이면 이미 파괴됐을 수 있어 != null 확인
            _views.Clear();
            _portAreas.Clear();
            _ctx = null;
        }

        // ── 좌표 변환 ─────────────────────────────

        /// <summary>칸 가운데의 월드 좌표. height = 바닥에서 띄울 높이.</summary>
        public Vector3 ToWorld(GridPos p, float height = 0f)
            => Origin + new Vector3((p.X + 0.5f) * cellSize, height, (p.Y + 0.5f) * cellSize);

        public Vector3 AreaCenter(GridPos anchor, GridPos size, float height = 0f)
            => ToWorld(anchor, height) + new Vector3(size.X - 1, 0f, size.Y - 1) * (cellSize * 0.5f);

        /// <summary>칸의 한쪽 가장자리 가운데 점 (벨트 위 물건 위치 계산용).</summary>
        public Vector3 EdgePoint(GridPos p, Direction side, float height = 0f)
            => ToWorld(p, height) + ToVector(side) * (cellSize * 0.5f);

        /// <summary>월드 좌표 → 칸. 높이(Y)는 무시한다. 맵 밖이면 false(cell 값은 계산돼 있음).</summary>
        public bool TryGetCell(Vector3 world, out GridPos cell)
        {
            var local = world - Origin;
            // FloorToInt: -0.3 → -1 (그냥 (int) 변환하면 0이 돼서 맵 밖 왼쪽이 0번 칸으로 잡힌다)
            cell = new GridPos(Mathf.FloorToInt(local.x / cellSize), Mathf.FloorToInt(local.z / cellSize));
            return _ctx != null && _ctx.Session.Grid.IsOwned(cell);
        }

        /// <summary>
        /// 화면에서 쏜 광선이 바닥 평면과 만나는 칸. 직교·원근 카메라 둘 다 된다.
        /// (콜라이더 없이 수학 평면으로 계산 → 설비 프리팹에 콜라이더를 안 달아도 됨)
        /// </summary>
        public bool TryRaycastCell(Ray ray, out GridPos cell)
        {
            bool hasPoint = TryRaycastGridPoint(ray, out var point);
            cell = new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            return hasPoint;
        }

        public bool TryRaycastGridPoint(Ray ray, out Vector2 point)
        {
            if (!TryProjectPoint(ray, out point)) return false;
            return _ctx != null && _ctx.Session.Grid.IsOwned(
                new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));
        }

        internal bool TryProjectPoint(Ray ray, out Vector2 point)
        {
            point = default;
            var ground = new Plane(Vector3.up, transform.position);
            if (!ground.Raycast(ray, out float distance)) return false;
            var local = ray.GetPoint(distance) - Origin;
            point = new Vector2(local.x / cellSize, local.z / cellSize);
            return true;
        }

        /// <summary>방향 → 월드 단위 벡터. Up → (0,0,1).</summary>
        public static Vector3 ToVector(Direction d)
        {
            var o = d.ToOffset();
            return new Vector3(o.X, 0f, o.Y);
        }

        /// <summary>프리팹은 "앞(+Z, 파란 화살표)을 바라보게" 만드는 규칙. Up=0°, Right=90° …</summary>
        public static Quaternion FacingToRotation(Direction d) => Quaternion.Euler(0f, 90f * (int)d, 0f);

        // ── 뷰 관리 ──────────────────────────────

        /// <summary>Core 설비의 화면 모델. 없으면 null. (인스펙터·입력에서 하이라이트할 때)</summary>
        public FacilityView GetView(Facility facility)
            => facility != null && _views.TryGetValue(facility, out var v) ? v : null;

        // 바닥 칸보다 먼저 카메라에 가까운 창고 모델과 출고구를 검사한다.
        internal Facility PickFacility(Ray ray, out TransportRobot robot)
        {
            float nearest = float.PositiveInfinity;
            Facility selected = null;
            foreach (var view in _views.Values)
            {
                float distance = view switch
                {
                    StorageFacilityView storage => storage.HitDistance(ray),
                    TransportFacilityView transport => transport.HitDistance(ray),
                    OutboundFacilityView outbound => outbound.HitDistance(ray),
                    _ => float.PositiveInfinity
                };
                if (distance >= nearest) continue;
                nearest = distance;
                selected = view.Model;
            }
            robot = null;
            foreach (var pair in _robots)
            {
                float distance = pair.Value.HitDistance(ray);
                if (distance >= nearest || pair.Key.State == RobotState.Offline) continue;
                nearest = distance;
                robot = pair.Key;
            }
            return selected;
        }

        // 설치 이벤트 → 에셋에서 프리팹 찾아 생성 → 모델과 연결.
        private void Spawn(Facility facility)
        {
            var def = _ctx.Database.FindFacility(facility.Spec.Id);
            if (def == null || def.Prefab == null)
            {
                Debug.LogWarning($"[GridView] '{facility.Spec.Id}'의 프리팹이 없습니다.", this);
                return;   // 프리팹이 없어도 로직은 정상 동작(화면에만 안 보임)
            }
            var view = Instantiate(def.Prefab, facilityRoot);
            view.name = $"{facility.Spec.Id} {facility.Position}";   // 하이어라키에서 찾기 쉽게
            view.Bind(facility, this);
            _views[facility] = view;
            RefreshFacilityPorts(facility);
        }

        private void OnFacilityRemoved(Facility facility, float refund)
        {
            Despawn(facility);
            if (_portAreas.TryGetValue(facility, out var old))
            {
                _portAreas.Remove(facility);
                RefreshAdjacentBelts(old.position, old.size);
            }
        }

        private void RefreshFacilityPorts(Facility facility)
        {
            if (facility is BeltFacility || !(facility is IItemReceiver || facility is InboundFacility)) return;
            var position = facility.Position;
            var size = facility.Size;
            if (_portAreas.TryGetValue(facility, out var old) && (old.position != position || old.size != size))
                RefreshAdjacentBelts(old.position, old.size);
            _portAreas[facility] = (position, size);
            RefreshAdjacentBelts(position, size);
        }

        private void RefreshAdjacentBelts(GridPos position, GridPos size)
        {
            for (int x = 0; x < size.X; x++)
            {
                OnConveyorChanged(position + new GridPos(x, -1));
                OnConveyorChanged(position + new GridPos(x, size.Y));
            }
            for (int y = 0; y < size.Y; y++)
            {
                OnConveyorChanged(position + new GridPos(-1, y));
                OnConveyorChanged(position + new GridPos(size.X, y));
            }
        }

        private void OnConveyorChanged(GridPos position)
        {
            var belt = _ctx.Session.Grid.Get(position) as BeltFacility;
            if (belt != null) OnFacilityChanged(belt);
        }

        // ?. 를 쓰지 않은 이유: Unity 오브젝트는 파괴돼도 C# null이 아니라서 ?.가 제대로 못 거른다.
        private void OnFacilityChanged(Facility facility)
        {
            var view = GetView(facility);
            if (view != null) view.OnModelChanged();
            RefreshFacilityPorts(facility);
        }

        private void Despawn(Facility facility)
        {
            if (!_views.TryGetValue(facility, out var view)) return;
            _views.Remove(facility);
            if (view == null) return;
            view.OnUnbind();          // 위에 올려 둔 물건 모델들을 풀에 돌려줌
            Destroy(view.gameObject);
        }

        // 매 프레임 로봇 그림을 Core 로봇 목록에 맞춰 그린다.
        private void LateUpdate()
        {
            if (_ctx == null) return;
            var robots = _ctx.Session.Simulation.Robots;

            // 없어진 로봇(출고구 철거)의 그림 지우기
            _goneRobots.Clear();
            foreach (var robot in _robots.Keys)
                if (!Contains(robots, robot)) _goneRobots.Add(robot);
            foreach (var robot in _goneRobots)
            {
                _robots[robot].Dispose();
                _robots.Remove(robot);
            }

            // 새 로봇은 그림을 만들고, 전부 그리기
            for (int i = 0; i < robots.Count; i++)
            {
                if (!_robots.TryGetValue(robots[i], out var view))
                {
                    view = new TransportRobotView(this);
                    _robots.Add(robots[i], view);
                }
                view.Render(robots[i], robots[i] == _ctx.Selection.Robot);
            }
        }

        private static bool Contains(IReadOnlyList<TransportRobot> list, TransportRobot robot)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == robot) return true;
            return false;
        }

        private bool IsReachable(Facility facility, IReadOnlyList<TransportRobot> robots)
        {
            for (int i = 0; i < robots.Count; i++)
            {
                var robot = robots[i];
                if (robot.CanReach(facility)) return true;
            }
            return false;
        }

        private GUIStyle _accessWarning;

        private void OnGUI()
        {
            if (_ctx == null || Event.current.type != EventType.Repaint) return;
            var robots = _ctx.Session.Simulation.Robots;
            var camera = Camera.main;
            if (camera == null) return;
            foreach (var facility in _views.Keys)
            {
                string warning = AccessWarning(facility, robots);
                if (warning == null) continue;
                var point = camera.WorldToScreenPoint(AreaCenter(facility.Position, facility.Size, cellSize * 0.8f));
                if (point.z <= 0) continue;
                if (_accessWarning == null)
                {
                    _accessWarning = new GUIStyle(GUI.skin.box)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontStyle = FontStyle.Bold,
                        fontSize = 13
                    };
                    _accessWarning.normal.textColor = new Color(1f, 0.76f, 0.25f);
                }
                var rect = new Rect(point.x - 54, Screen.height - point.y - 12, 108, 24);
                GUI.Box(rect, warning, _accessWarning);
            }
        }

        private string AccessWarning(Facility facility, IReadOnlyList<TransportRobot> robots)
        {
            // 해시 분류기: 물건이 출구에서 나가지 못하고 멈춰 있을 때만(벨트 없음, 앞이 꽉 참).
            if (facility is HashSorterFacility hash)
                return hash.Blocked ? "! 출력 막힘" : null;
            bool port = facility is OutboundFacility;
            if ((!port && !(facility is StorageFacility)) || IsReachable(facility, robots)) return null;
            return port ? "! 출고구 막힘" : "! 창고 접근 불가";
        }

        // 씬 뷰에 격자 선 그리기(에디터 전용, 게임 화면엔 안 보임).
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.2f);
            var o = Origin;
            int w = Width, h = Height;
            if (_ctx != null)
            {
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new GridPos(x, y);
                    if (_ctx.Session.Grid.IsOwned(p))
                        Gizmos.DrawWireCube(ToWorld(p), new Vector3(cellSize, 0f, cellSize));
                }
                return;
            }
            for (int x = 0; x <= w; x++)
                Gizmos.DrawLine(o + new Vector3(x * cellSize, 0f, 0f), o + new Vector3(x * cellSize, 0f, h * cellSize));
            for (int z = 0; z <= h; z++)
                Gizmos.DrawLine(o + new Vector3(0f, 0f, z * cellSize), o + new Vector3(w * cellSize, 0f, z * cellSize));
        }
    }
}
