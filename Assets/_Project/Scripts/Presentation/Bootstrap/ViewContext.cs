// ───────────────────────────────────────────────────────────────
// [1단계 버전] 세션·데이터·러너만 있다.
//  2단계: 격자 뷰(Grid)·선택 상태(SelectionModel) 추가(완성본)
// ───────────────────────────────────────────────────────────────
using Mosaic.Core;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 화면 쪽 공용 묶음. 뷰들은 FindObjectOfType이나 싱글턴 대신 이걸 Bind로 받는다.
    /// Core의 SimContext와 같은 역할을 화면 쪽에서 하는 "가방".
    /// </summary>
    /// <remarks>
    /// 들어 있는 것: 게임(Session), 에셋 목차(Database), 시간 조절(Runner).
    /// (2단계: 격자 화면(Grid)·선택 상태(Selection) 추가)
    /// GameBootstrap이 하나 만들어 모든 뷰에 똑같이 나눠 준다.
    /// 솔직히 작은 프로젝트에선 뷰가 [SerializeField]로 직접 참조해도 충분하다(단순화 후보).
    /// 이걸 쓰는 장점은 "게임 시작 전에 모든 뷰가 준비됐다"는 순서 보장과, 인스펙터 연결 실수가 줄어든다는 것.
    /// </remarks>
    public sealed class ViewContext
    {
        public ViewContext(GameSession session, GameDatabase database, SimulationRunner runner)
        {
            Session = session;
            Database = database;
            Runner = runner;
        }

        /// <summary>게임 한 판. 명령(StartRun 등)을 부르거나 상태(돈, 단계)를 읽는다.</summary>
        public GameSession Session { get; }
        /// <summary>에셋 목차. (2단계부터 설비 Id → 프리팹·아이콘 찾을 때 쓴다)</summary>
        public GameDatabase Database { get; }
        /// <summary>배속·일시정지.</summary>
        public SimulationRunner Runner { get; }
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
}
