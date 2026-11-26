using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>입력 상태의 변경만 구독해 선택 후보와 조작법을 표시한다.</summary>
    public sealed class ConveyorPlacementHintView : MonoBehaviour
    {
        [SerializeField] private TMPro.TextMeshProUGUI _label;
        private GridPlacementInputController _input;
        private int _lastCount = -1;
        private int _lastIndex = -1;
        private int _lastMode = -1;
        private ConveyorPlacementCandidate _lastCandidate;

        public void Bind(GridPlacementInputController input)
        {
            Unbind();
            _input = input;
            _lastMode = -1;
            if (_input != null) _input.OnPreviewChanged += Refresh;
            Refresh();
        }

        public void Unbind()
        {
            if (_input != null) _input.OnPreviewChanged -= Refresh;
            _input = null;
            if (_label != null) _label.enabled = false;
        }

        private void Refresh()
        {
            bool isVisible = _input != null && _input.HasConveyorPreview;
            _label.enabled = isVisible;
            if (!isVisible) { _lastMode = -1; return; }
            int mode = _input.IsPathPlacement ? 1 : _input.IsPlacementPending ? 2 : 0;
            int count = _input.CandidateCount;
            int index = _input.CandidateIndex;
            ConveyorPlacementCandidate candidate = _input.PreviewCandidate;
            if (mode == _lastMode && count == _lastCount && index == _lastIndex && candidate.Connections == _lastCandidate.Connections
                && candidate.Flow.Equals(_lastCandidate.Flow)) return;
            _lastMode = mode;
            _lastCount = count;
            _lastIndex = index;
            _lastCandidate = candidate;
            if (mode == 1) _label.text = "DRAG: path only | Visit an existing endpoint to connect";
            else if (count == 0) _label.text = _input.CanStartFromPreview ? "Existing belt: drag from free OUT to extend" : "Placement unavailable";
            else
            {
                string links = candidate.Connections == ConveyorConnections.None ? "No links" : $"Links: {candidate.Connections}";
                _label.text = $"{index + 1}/{count}  {links}  IN:{candidate.Flow.InputSide} OUT:{candidate.Flow.OutputSide}  |  Tab / Shift+Tab";
            }
        }

        private void OnDisable() => Unbind();
    }
}
