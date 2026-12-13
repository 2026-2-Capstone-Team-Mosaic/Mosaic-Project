using System.Collections.Generic;

namespace Mosaic.Core
{
    internal sealed class RobotMovement
    {
        private const float StepSeconds = 0.2f;
        private readonly IPathfinder _path;
        private readonly Stack<GridPos> _steps = new Stack<GridPos>();
        private float _elapsed;

        public RobotMovement(IPathfinder path) => _path = path;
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
