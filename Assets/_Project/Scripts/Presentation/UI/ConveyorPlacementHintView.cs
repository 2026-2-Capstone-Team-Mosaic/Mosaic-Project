using UnityEngine;

namespace Mosaic.Presentation
{
    public sealed class ConveyorPlacementHintView : MonoBehaviour
    {
        [SerializeField] private TMPro.TextMeshProUGUI _label;
        private GridPlacementInputController _input;

        public void Bind(GridPlacementInputController input)
        {
            Unbind();
            _input = input;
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
            if (_label == null) return;
            bool isVisible = _input != null && _input.ShowConveyorInputHint;
            _label.enabled = isVisible;
            if (isVisible) _label.text = "Drag to lay and connect belts | Retrace to undo the last step";
        }

        private void OnDisable() => Unbind();
    }
}
