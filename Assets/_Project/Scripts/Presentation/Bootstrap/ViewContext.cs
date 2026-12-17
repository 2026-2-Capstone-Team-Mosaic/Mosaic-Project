using System;
using Mosaic.Core;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 화면 쪽 공용 묶음. 뷰들은 FindObjectOfType이나 싱글턴 대신 이걸 Bind로 받는다.
    /// Core의 SimContext와 같은 역할을 화면 쪽에서 하는 "가방".
    /// </summary>
    /// <remarks>
    /// 들어 있는 것: 게임(Session), 에셋 목차(Database), 격자 화면(Grid), 시간 조절(Runner), 선택 상태(Selection).
    /// GameBootstrap이 하나 만들어 모든 뷰에 똑같이 나눠 준다.
    /// 솔직히 작은 프로젝트에선 뷰가 [SerializeField]로 직접 참조해도 충분하다(단순화 후보).
    /// 이걸 쓰는 장점은 "게임 시작 전에 모든 뷰가 준비됐다"는 순서 보장과, 인스펙터 연결 실수가 줄어든다는 것.
    /// </remarks>
    public sealed class ViewContext
    {
        public ViewContext(GameSession session, GameDatabase database, GridView grid,
                           SimulationRunner runner, SelectionModel selection)
        {
            Session = session;
            Database = database;
            Grid = grid;
            Runner = runner;
            Selection = selection;
        }

        /// <summary>게임 한 판. 명령(StartRun 등)을 부르거나 상태(돈, 단계)를 읽는다.</summary>
        public GameSession Session { get; }
        /// <summary>에셋 목차. 설비 Id → 프리팹·아이콘 찾을 때.</summary>
        public GameDatabase Database { get; }
        /// <summary>격자 화면. 칸 ↔ 월드 좌표 변환, 설비 모델 찾기.</summary>
        public GridView Grid { get; }
        /// <summary>배속·일시정지.</summary>
        public SimulationRunner Runner { get; }
        /// <summary>지금 고른 설치 도구 / 클릭한 설비.</summary>
        public SelectionModel Selection { get; }
        // 팝업을 닫은 프레임의 클릭이나 Enter가 게임 조작으로도 처리되지 않게 한다.
        private int _closedFrame = -1;
        private bool _dialogOpen;
        public bool GameInputBlocked => _dialogOpen || _closedFrame == UnityEngine.Time.frameCount;
        public void SetDialogOpen(bool open)
        {
            _dialogOpen = open;
            if (!open) _closedFrame = UnityEngine.Time.frameCount;
        }
        /// <summary>게임 이벤트 목록(Session.Events 지름길). Bind에서 +=, Unbind에서 -= 로 쓴다.</summary>
        public GameEvents Events => Session.Events;
    }

    /// <summary>
    /// GameBootstrap이 시작할 때 Bind를 불러 주는 화면 요소라는 표시.
    /// 인터페이스인 이유: 뷰들은 이미 MonoBehaviour를 상속하고 있어서 부모 클래스를 하나 더 가질 수 없다.
    /// </summary>
    public interface ISessionView
    {
        /// <summary>게임 시작 직전 1번. 여기서 이벤트를 += 구독하고 context를 필드에 저장한다.</summary>
        void Bind(ViewContext context);
        /// <summary>씬 종료 시 1번. Bind에서 += 한 것을 전부 -= 해제한다.</summary>
        void Unbind();
    }

    /// <summary>
    /// "지금 무엇을 고르고 있나" (설치할 설비 / 클릭한 설비). 화면 쪽 상태라 Core에 두지 않는다.
    /// 툴바·입력·인스펙터가 서로를 모른 채 이것만 공유한다.
    /// </summary>
    /// <remarks>
    /// 예) 툴바 버튼 클릭 → SetBuildTool → Changed 이벤트 → 입력 컨트롤러는 설치 모드로, 인스펙터는 닫힘.
    /// 툴바가 입력 컨트롤러를 직접 부르지 않아서, 둘 중 하나를 지우거나 바꿔도 다른 쪽이 안 깨진다.
    /// Core의 GameEvents가 아니라 C# event 하나(Changed)만 쓰는 이유: 선택 상태는 게임 규칙이 아니라 화면 상태라서.
    /// </remarks>
    public sealed class SelectionModel
    {
        /// <summary>설치하려고 고른 설비 종류. null이면 설치 모드 아님.</summary>
        public bool Expanding { get; private set; }
        public FacilityDefinition BuildTool { get; private set; }
        /// <summary>설치할 방향. R 키로 돌린다.</summary>
        public Direction BuildFacing { get; private set; } = Direction.Right;
        /// <summary>클릭해서 선택한 설비(인스펙터에 표시). null이면 없음.</summary>
        public Facility Selected { get; private set; }

        /// <summary>위 셋 중 하나라도 바뀌면 발생. 받는 쪽이 필요한 값을 다시 읽는다.</summary>
        public event Action Changed;

        /// <summary>설치 도구 고르기. 도구를 고르면 기존 선택은 해제(둘은 동시에 안 씀).</summary>
        public void SetBuildTool(FacilityDefinition def)
        {
            Expanding = false;
            BuildTool = def;
            if (def != null) Selected = null;
            Changed?.Invoke();
        }

        /// <summary>설치 방향 시계 방향 회전.</summary>
        public void ToggleExpansion()
        {
            Expanding = !Expanding;
            BuildTool = null;
            Selected = null;
            Changed?.Invoke();
        }

        public void RotateBuildFacing()
        {
            BuildFacing = BuildFacing.RotateCW();
            Changed?.Invoke();
        }

        /// <summary>설비 선택(클릭).</summary>
        public void Select(Facility facility)
        {
            Selected = facility;
            Changed?.Invoke();
        }

        /// <summary>전부 해제(ESC).</summary>
        public void Clear()
        {
            Expanding = false;
            BuildTool = null;
            Selected = null;
            Changed?.Invoke();
        }
    }
}
