using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// "출고구 옆 창고 여러 개 중 어디서 무엇을 꺼낼까, 몇 초 걸릴까"를 정하는 정책.
    /// 지금 구현은 SequentialPickPolicy 하나.
    /// </summary>
    /// <remarks>
    /// 인터페이스로 뺀 이유: 확인 방식(차례로 vs 동시에), 로봇 도입 후의 병렬 꺼내기 등
    /// 기획이 바뀌면 이 클래스만 갈아 끼우면 된다(GameSessionSetup.PickPolicy).
    /// 이건 구현이 바뀔 가능성이 실제로 있는 곳이라, 인터페이스가 의미 있는 경우다.
    /// </remarks>
    public interface IPickPolicy
    {
        /// <summary>
        /// 꺼낼 물건과 시간을 정한다. 창고 상태는 바꾸지 않는다(실제 꺼내기는 출고구가 함).
        /// 꺼낼 게 없으면 result.Success = false.
        /// </summary>
        /// <param name="containers">출고구에 붙은 창고들(출고구 앞쪽 제외).</param>
        /// <param name="cost">시간 계산표(BalanceSettings.PickCost).</param>
        PickResult Decide(Order order, IOrderRule rule, IReadOnlyList<IItemContainer> containers, PickCostModel cost);
    }
}
