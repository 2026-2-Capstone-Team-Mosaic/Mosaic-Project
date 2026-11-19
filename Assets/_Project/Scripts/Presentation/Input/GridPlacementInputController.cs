using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>Input System 이벤트를 배치 명령으로 바꾼다. Update 폴링이나 물리 Raycast는 사용하지 않는다.</summary>
    public sealed class GridPlacementInputController : MonoBehaviour
    {
        private InputActionMap _actions;
        private InputAction _point;
        private GridPlacementService _service;
        private GridPlacementView _view;
        private Camera _worldCamera;
        private GridPlacementStroke _stroke;

        public Direction Facing { get; private set; } = Direction.Up;
        public PlacementCheck LastResult { get; private set; }
        public bool IsDragging => _stroke != null && _stroke.IsActive;
        public GridStrokeAction DragAction => _stroke == null ? GridStrokeAction.None : _stroke.Action;
        public event Action<PlacementCheck> OnActionFailed;

        public void Bind(GridPlacementService service, GridPlacementView view, Camera worldCamera)
        {
            Unbind();
            _service = service ?? throw new ArgumentNullException(nameof(service));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (worldCamera == null) throw new ArgumentNullException(nameof(worldCamera));
            _view = view;
            _worldCamera = worldCamera;
            _stroke = new GridPlacementStroke(service);
            EnsureActions();
            if (isActiveAndEnabled)
            {
                _actions.Enable();
                RefreshPreview();
            }
        }

        public void Unbind()
        {
            EndStroke();
            if (_actions != null) _actions.Disable();
            if (_view != null) _view.HidePreview();
            _service = null;
            _view = null;
            _worldCamera = null;
            _stroke = null;
        }

        private void EnsureActions()
        {
            if (_actions != null) return;
            _actions = new InputActionMap("GridPlacement");
            _point = _actions.AddAction("Point", InputActionType.PassThrough, "<Mouse>/position");
            _point.wantsInitialStateCheck = true; // 재활성화 후 마우스가 움직이지 않아도 현재 좌표를 복구한다.
            _point.performed += OnPoint;
            InputAction place = _actions.AddAction("Place", InputActionType.Button, "<Mouse>/leftButton");
            place.performed += OnPlace;
            place.canceled += OnPlaceReleased;
            InputAction remove = _actions.AddAction("Remove", InputActionType.Button, "<Mouse>/rightButton");
            remove.performed += OnRemove;
            remove.canceled += OnRemoveReleased;
            _actions.AddAction("Rotate", InputActionType.Button, "<Keyboard>/r").performed += OnRotate;
        }

        private bool TryGetHoveredCell(out GridPos position)
        {
            position = default;
            if (!TryGetGridPoint(out Vector2 point)) return false;
            position = new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            return true;
        }

        private bool TryGetGridPoint(out Vector2 position)
        {
            position = default;
            if (_service == null || _view == null || _worldCamera == null) return false;
            Vector2 point = _point.ReadValue<Vector2>();
            if (!_worldCamera.pixelRect.Contains(point)) return false;
            return _view.TryGetGridPoint(_worldCamera.ScreenPointToRay(point), out position);
        }

        private void RefreshPreview()
        {
            if (_view == null) return;
            if (TryGetHoveredCell(out GridPos position))
                _view.ShowPreview(position, Facing, _service.CanPlace(position) == PlacementCheck.Ok);
            else
                _view.HidePreview();
        }

        private void OnPoint(InputAction.CallbackContext context)
        {
            if (IsDragging)
            {
                if (TryGetGridPoint(out Vector2 point))
                {
                    if (_stroke.ContinueStroke(point.x, point.y, Facing) > 0) RecordResult(_stroke.LastResult);
                }
                else
                    _stroke.BreakSegment();
            }
            RefreshPreview();
        }

        private void OnPlace(InputAction.CallbackContext context)
        {
            BeginStroke(GridStrokeAction.Place);
        }

        private void OnRemove(InputAction.CallbackContext context)
        {
            BeginStroke(GridStrokeAction.Remove);
        }

        private void BeginStroke(GridStrokeAction action)
        {
            if (_stroke == null || !TryGetGridPoint(out Vector2 point)) return;
            if (!_stroke.BeginStroke(action, point.x, point.y, Facing)) return;
            RecordResult(_stroke.LastResult);
            RefreshPreview();
        }

        private void OnPlaceReleased(InputAction.CallbackContext context)
        {
            if (DragAction == GridStrokeAction.Place) EndStroke();
        }

        private void OnRemoveReleased(InputAction.CallbackContext context)
        {
            if (DragAction == GridStrokeAction.Remove) EndStroke();
        }

        private void EndStroke()
        {
            if (_stroke != null) _stroke.EndStroke();
        }

        private void OnRotate(InputAction.CallbackContext context)
        {
            var keyboard = context.control.device as Keyboard;
            bool isShiftPressed = keyboard != null && keyboard.shiftKey.isPressed;
            if (isShiftPressed)
            {
                if (TryGetHoveredCell(out GridPos position)) RecordResult(_service.TryRotate(position));
            }
            else
                Facing = Facing.RotateCW();
            RefreshPreview();
        }

        private void RecordResult(PlacementCheck result)
        {
            LastResult = result;
            if (result != PlacementCheck.Ok && result != PlacementCheck.Empty) OnActionFailed?.Invoke(result);
        }

        private void OnEnable()
        {
            if (_service == null || _actions == null) return;
            _actions.Enable();
            RefreshPreview();
        }

        private void OnDisable()
        {
            EndStroke();
            if (_actions != null) _actions.Disable();
            if (_view != null) _view.HidePreview();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) return;
            EndStroke();
            if (_view != null) _view.HidePreview();
        }

        private void OnDestroy()
        {
            Unbind();
            if (_actions != null) _actions.Dispose();
        }
    }
}
