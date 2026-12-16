using System.Collections.Generic;

namespace Mosaic.Core
{
    internal sealed class RobotMovement
    {
        private readonly IPathfinder _path;
        private readonly RobotSettings _settings;   // 한 칸 시간은 매번 읽는다(에셋 값을 바꾸면 바로 반영)
        private readonly Stack<GridPos> _steps = new Stack<GridPos>();
        private float _elapsed;

        public RobotMovement(IPathfinder path, RobotSettings settings)
        {
            _path = path;
            _settings = settings;
        }

        private float StepSeconds => _settings.SecondsPerTile;
        public GridPos Position { get; private set; }
        public GridPos Next => _steps.Count == 0 ? Position : _steps.Peek();
        public float Progress => _steps.Count == 0 ? 0 : _elapsed / StepSeconds;

        public void StopAt(GridPos position)
        {
            Position = position;
            _steps.Clear();
            _elapsed = 0;
        }

        public bool RouteTo(Facility target)
        {
            _elapsed = 0;
            _path.Search(Position);
            return _path.Plan(target, _steps);
        }

        public bool Arrive(float dt)
        {
            _elapsed += dt;
            while (_steps.Count > 0 && _elapsed >= StepSeconds)
            {
                Position = _steps.Pop();
                _elapsed -= StepSeconds;
            }
            return _steps.Count == 0;
        }
    }
}
