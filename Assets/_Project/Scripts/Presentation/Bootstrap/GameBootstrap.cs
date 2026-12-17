using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 씬의 유일한 시작점(Composition Root). 여기서만 객체를 만들고 서로 연결한다.
    /// 다른 스크립트는 "누가 나를 만들었는지" 몰라도 되고, Bind로 받은 것만 쓴다.
    /// </summary>
    /// <remarks>
    /// 씬 구성 예:
    ///   GameBootstrap (이 컴포넌트, database 연결)
    ///   ├─ SimulationRunner
    ///   ├─ GridView
    ///   ├─ BuildInputController
    ///   └─ Canvas (HudView, TimeControlView, BuildToolbarView, InspectorView, DayResultView …)
    ///
    /// 모드 선택 후 시작 순서:
    ///  1) GameDatabase 에셋 → GameSession 생성 (Core 세계가 만들어짐)
    ///  2) ViewContext 생성 (화면 쪽 공용 묶음)
    ///  3) 모든 뷰에 Bind(context) → 뷰들이 이벤트 구독
    ///  4) StartNewGame → 고정 설비 배치 이벤트 등이 나감 → 이미 구독한 뷰들이 받아서 그림
    ///  3과 4의 순서가 바뀌면 첫 화면에 입고구·출고구가 안 보인다.
    ///
    /// Awake에서는 모드 선택 화면만 열고 입력과 시뮬레이션은 선택 후 연결한다.
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Tooltip("게임 데이터 목차 에셋. 필수.")]
        [SerializeField] private GameDatabase database;
        [Tooltip("프레임 시간 → 고정 스텝 변환기. 필수.")]
        [SerializeField] private SimulationRunner runner;
        [Tooltip("격자·설비 3D 표시. 필수.")]
        [SerializeField] private GridView grid;
        [Tooltip("비워 두면 씬 전체에서 ISessionView를 찾는다.")]
        [SerializeField] private List<MonoBehaviour> views = new List<MonoBehaviour>();
        [Tooltip("몇 일차부터 시작할지. 테스트할 때 5로 바꾸면 Day 5부터.")]
        [SerializeField] private int startDay = 1;

        [SerializeField] private ModeMenu menu;
        private GameSession _session;

        // Bind 해 준 뷰 목록. OnDestroy에서 같은 목록에 Unbind 하려고 기억해 둔다.
        private readonly List<ISessionView> _bound = new List<ISessionView>();

        /// <summary>디버그·에디터 도구용. 일반 뷰는 이걸 쓰지 말고 Bind로 받은 ViewContext를 쓸 것.</summary>
        public GameSession Session => _session;

        private void Awake()
        {
            if (database == null)
            {
                Debug.LogError("[GameBootstrap] GameDatabase가 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (SlideRunner.MosaicSlideMode() != 0)
            {
                gameObject.AddComponent<SlideRunner>().Initialize(database, grid);
                return;
            }
#endif
            menu.Show(StartSession);
        }

        private void StartSession(bool playground)
        {
            if (_session != null) return;

            // 1) Core 세계 만들기. 에셋(Presentation) → 순수 데이터(Core)로 넘기는 곳은 여기 하나.
            _session = new GameSession(new GameSessionSetup
            {
                IsPlayground = playground,
                Balance = database.Balance,
                Days = database.CreateDayProvider(),
                Catalog = database.Facilities.Where(f => f != null).Select(f => f.Spec).ToList(),
                Map = playground ? database.PlaygroundMap : database.Map,
                // 정책을 바꾸고 싶으면 여기서 다른 구현을 넣는다. 예: PickPolicy = new ParallelPickPolicy()
            });

            // 2) 화면 쪽 공용 묶음
            var context = new ViewContext(_session, database, grid, runner, new SelectionModel());

            // 3) 순서 중요: 뷰가 이벤트를 구독한 "다음에" 게임을 시작해야 첫 배치 이벤트를 놓치지 않는다.
            //    grid·runner를 먼저 Bind 하는 이유: 다른 뷰가 Bind 안에서 Grid·Runner를 쓸 수 있어서.
            grid.Bind(context);
            runner.Bind(context);
            foreach (var view in FindViews())
            {
                if (playground && (view is DayIntroView || view is DayResultView ||
                    view is DebugHud || view is DebugEventLogger))
                {
                    ((MonoBehaviour)view).gameObject.SetActive(false);
                    continue;
                }
                view.Bind(context);
                _bound.Add(view);
            }

            // 4) 게임 시작
            _session.StartNewGame(startDay);
        }

        // 연결할 뷰 찾기. 목록을 직접 채웠으면 그걸, 비웠으면 씬 전체(비활성 포함)에서 ISessionView를 찾는다.
        // grid·runner는 위에서 따로 Bind 했으니 빼서 두 번 Bind 되지 않게.
        private IEnumerable<ISessionView> FindViews()
        {
            var list = views.Count > 0
                ? views.OfType<ISessionView>()
                : FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<ISessionView>();
            return list.Where(v => !ReferenceEquals(v, grid) && !ReferenceEquals(v, runner));
        }

        // 씬이 끝날 때: 모든 뷰의 이벤트 구독 해제. 안 하면 사라진 뷰를 이벤트가 계속 부르려다 에러가 난다.
        private void OnDestroy()
        {
            foreach (var view in _bound) view.Unbind();
            _bound.Clear();
            if (grid != null) grid.Unbind();
            if (runner != null) runner.Unbind();
        }
    }
}
