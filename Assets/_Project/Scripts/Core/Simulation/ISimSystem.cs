namespace Mosaic.Core
{
    /// <summary>
    /// 격자 위 설비가 아닌, 하루 동안 돌아가는 시스템(입고 일정, 주문 일정 …).
    /// 다음 학기의 물류 로봇·주문 트럭도 이걸 구현해서 Simulation.AddSystem 하면 붙는다.
    /// </summary>
    public interface ISimSystem
    {
        void OnDayStart(DayContext day);
        void Tick(float now, float dt);
        void OnDayEnd();
    }
}
