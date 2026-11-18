using System;
using System.Collections.Generic;

namespace Mosaic.Core
{
    /// <summary>
    /// 게임 단계 하나 (상태 패턴). 단계마다 "들어올 때/나갈 때/매 틱" 할 일을 자기 클래스에 둔다.
    /// if (phase == Build) ... else if (phase == Run) ... 가 코드 곳곳에 퍼지는 걸 막는다.
    /// 새 단계(예: 아침 브리핑, 이벤트 컷신)가 생기면 클래스 하나 추가 + Register.
    /// </summary>
    public interface IGamePhase
    {
        GamePhaseId Id { get; }
        void Enter();
        void Exit();
        void Tick(float dt);
    }

    /// <summary>단계 전환기(상태 머신).</summary>
    public sealed class GameFlow
    {
        private readonly Dictionary<GamePhaseId, IGamePhase> _phases = new Dictionary<GamePhaseId, IGamePhase>();
        private readonly GameEvents _events;

        public GameFlow(GameEvents events)
        {
            _events = events;
        }

        public IGamePhase Current { get; private set; }
        public GamePhaseId CurrentId => Current?.Id ?? GamePhaseId.None;

        public void Register(IGamePhase phase) => _phases[phase.Id] = phase;

        public void ChangeTo(GamePhaseId id)
        {
            if (!_phases.TryGetValue(id, out var next))
                throw new InvalidOperationException($"등록되지 않은 단계: {id}");

            var previous = CurrentId;
            Current?.Exit();
            Current = next;
            next.Enter();
            _events.RaisePhaseChanged(previous, id);
        }

        public void Tick(float dt) => Current?.Tick(dt);
    }
}
