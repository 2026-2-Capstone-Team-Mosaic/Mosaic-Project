using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>Handles drag placement for belts and click placement for other tiles.</summary>
    public sealed class GridPlacementInputController : MonoBehaviour
    {
        private InputActionMap _actions;
        private InputAction _point;
        private GridPlacementService _service;
        private GridPlacementView _view;
        private Camera _worldCamera;
        private GridPlacementStroke _stroke;
        private GridTileSelectionModel _selection;
        private GameEvents _events;
        [SerializeField] private RectTransform _toolbarRect;

        public Direction Facing { get; private set; } = Direction.Up;
        public PlacementCheck LastResult { get; private set; }
        private bool HasActiveStroke => _stroke != null && _stroke.IsActive;
        private bool HasGesture => HasActiveStroke;
        public bool IsDragging => HasActiveStroke && (_stroke.Action == GridStrokeAction.Remove || _stroke.CanDragPlace);
        public bool IsPathPlacement => HasActiveStroke && _stroke.Action == GridStrokeAction.Place && _stroke.CanDragPlace;
        public GridStrokeAction DragAction => _stroke == null ? GridStrokeAction.None : _stroke.Action;
        public string SelectedTileId => _selection != null ? _selection.SelectedTileId : _service != null ? _service.DefaultTileId : GridTileIds.Default;
        private string PreviewTileId => HasActiveStroke && _stroke.Action == GridStrokeAction.Place ? _stroke.TileId : SelectedTileId;
        public bool ShowConveyorInputHint { get; private set; }
        public event Action<PlacementCheck> OnActionFailed;
        public event Action OnPreviewChanged;

        public void Bind(GridPlacementService service, GridPlacementView view, Camera worldCamera, GridTileSelectionModel selection = null, GameEvents events = null)
        {
            Unbind();
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _worldCamera = worldCamera != null ? worldCamera : throw new ArgumentNullException(nameof(worldCamera));
            _stroke = new GridPlacementStroke(service, useImmediateDemoRules: true);
            _selection = selection;
            _events = events;
            if (_selection != null) _selection.OnSelectionChanged += OnSelectionChanged;
            if (_events != null)
            {
                _events.OnGridObjectPlaced += OnObjectChanged;
                _events.OnGridObjectRemoved += OnPositionChanged;
                _events.OnConveyorConnectionsChanged += OnPositionChanged;
            }
            EnsureActions();
            if (isActiveAndEnabled) { _actions.Enable(); RefreshPreview(); }
        }

        public void Unbind()
        {
            if (_selection != null) _selection.OnSelectionChanged -= OnSelectionChanged;
            if (_events != null)
            {
                _events.OnGridObjectPlaced -= OnObjectChanged;
                _events.OnGridObjectRemoved -= OnPositionChanged;
                _events.OnConveyorConnectionsChanged -= OnPositionChanged;
            }
            CancelGesture();
            if (_actions != null) _actions.Disable();
            _selection = null;
            _events = null;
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
            _point.wantsInitialStateCheck = true;
            _point.performed += OnPoint;
            InputAction place = _actions.AddAction("Place", InputActionType.Button, "<Mouse>/leftButton");
            place.performed += OnPlace;
            place.canceled += OnPlaceReleased;
            InputAction remove = _actions.AddAction("Remove", InputActionType.Button, "<Mouse>/rightButton");
            remove.performed += OnRemove;
            remove.canceled += OnRemoveReleased;
            _actions.AddAction("Rotate", InputActionType.Button, "<Keyboard>/r").performed += OnRotate;
        }

        private static GridPos Cell(Vector2 point) => new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private bool TryGetGridPoint(out Vector2 position)
            => TryGetGridPoint(_point.ReadValue<Vector2>(), out position);

        private bool TryGetGridPoint(Vector2 point, out Vector2 position)
        {
            position = default;
            if (_service == null || _worldCamera == null || _view == null) return false;
            return !IsPointerOverToolbar(point) && _worldCamera.pixelRect.Contains(point)
                && _view.TryGetGridPoint(_worldCamera.ScreenPointToRay(point), out position);
        }

        private void RefreshPreview()
        {
            if (_view == null) return;
            _view.ClearDragConnection();
            ShowConveyorInputHint = PreviewTileId == GridTileIds.Conveyor && DragAction != GridStrokeAction.Remove;
            if (ShowConveyorInputHint || DragAction == GridStrokeAction.Remove || !TryGetGridPoint(out Vector2 point))
                _view.HidePreview();
            else
            {
                GridPos position = Cell(point);
                _view.ShowPreview(position, Facing, _service.CanPlace(position) == PlacementCheck.Ok, PreviewTileId);
            }
            if (IsPathPlacement && _stroke.LastPathPosition is GridPos last)
                _view.ShowDragDirection(last);
            OnPreviewChanged?.Invoke();
        }

        private void OnPoint(InputAction.CallbackContext context)
        {
            if (IsDragging)
            {
                if (TryGetGridPoint(out Vector2 point))
                {
                    if (_stroke.ContinueStroke(point.x, point.y, Facing) > 0) RecordResult(_stroke.LastResult);
                }
                else _stroke.BreakSegment();
            }
            RefreshPreview();
        }

        private void OnPlace(InputAction.CallbackContext context)
        {
            if (HasGesture || !TryGetGridPoint(out Vector2 point)) return;
            BeginStroke(GridStrokeAction.Place, point);
        }

        private void OnRemove(InputAction.CallbackContext context)
        {
            if (HasGesture || !TryGetGridPoint(out Vector2 point)) return;
            BeginStroke(GridStrokeAction.Remove, point);
        }

        private void BeginStroke(GridStrokeAction action, Vector2 point)
        {
            if (!_stroke.BeginStroke(action, point.x, point.y, Facing, SelectedTileId)) return;
            RecordResult(_stroke.LastResult);
            RefreshPreview();
        }

        private void OnPlaceReleased(InputAction.CallbackContext context)
        {
            bool hasPoint = context.control.device is Mouse mouse
                ? TryGetGridPoint(mouse.position.ReadValue(), out Vector2 point)
                : TryGetGridPoint(out point);
            if (HasActiveStroke && _stroke.Action == GridStrokeAction.Place)
            {
                if (IsPathPlacement && hasPoint)
                {
                    if (_stroke.ContinueStroke(point.x, point.y, Facing) > 0) RecordResult(_stroke.LastResult);
                }
                _stroke.EndStroke();
            }
            RefreshPreview();
        }

        private void OnRemoveReleased(InputAction.CallbackContext context)
        {
            if (HasActiveStroke && _stroke.Action == GridStrokeAction.Remove) _stroke.EndStroke();
            RefreshPreview();
        }

        private void CancelGesture()
        {
            ShowConveyorInputHint = false;
            if (_stroke != null) _stroke.EndStroke();
            if (_view != null)
            {
                _view.ClearDragConnection();
                _view.HidePreview();
            }
            OnPreviewChanged?.Invoke();
        }

        public bool IsPointerOverToolbar(Vector2 point)
            => _toolbarRect != null && _toolbarRect.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_toolbarRect, point, null);

        private void OnSelectionChanged(GridTileDefinition definition) => RefreshPreview();
        private void OnObjectChanged(GridPlacement placement) => RefreshPreview();
        private void OnPositionChanged(GridPos position) => RefreshPreview();

        private void OnRotate(InputAction.CallbackContext context)
        {
            if (PreviewTileId == GridTileIds.Conveyor) return;
            var keyboard = context.control.device as Keyboard;
            if (keyboard != null && keyboard.shiftKey.isPressed)
            {
                if (TryGetGridPoint(out Vector2 point) && !_service.Conveyors.TryGetFlow(Cell(point), out _))
                    RecordResult(_service.TryRotate(Cell(point)));
            }
            else Facing = Facing.RotateCW();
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
        private void OnDisable() { CancelGesture(); if (_actions != null) _actions.Disable(); }
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) CancelGesture(); }
        private void OnDestroy() => Unbind();
    }
}
