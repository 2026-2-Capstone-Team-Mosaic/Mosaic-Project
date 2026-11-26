using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>클릭 후보 확정과 경로 드래그를 구분한다. 첫 누름에서는 컨베이어를 아직 생성하지 않는다.</summary>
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
        private readonly ConveyorPlacementCandidate[] _candidates = new ConveyorPlacementCandidate[ConveyorConnectionService.MaxPlacementCandidates];
        private bool _isConveyorPending;
        private Vector2 _pressedPoint;
        private GridPos _pressedCell;
        private Direction _pressedFacing;
        private ConveyorPlacementCandidate _pressedCandidate;
        private bool _hasPressedCandidate;
        private bool _hasCandidateCell;
        private GridPos _candidateCell;
        private Direction _candidateFacing;
        private ConveyorPlacementCandidate _previewCandidate;

        public Direction Facing { get; private set; } = Direction.Up;
        public PlacementCheck LastResult { get; private set; }
        private bool HasActiveStroke => _stroke != null && _stroke.IsActive;
        private bool HasGesture => HasActiveStroke || _isConveyorPending;
        public bool IsPlacementPending => _isConveyorPending;
        public bool IsDragging => HasActiveStroke && (_stroke.Action == GridStrokeAction.Remove || _stroke.CanDragPlace);
        public bool IsPathPlacement => HasActiveStroke && _stroke.Action == GridStrokeAction.Place && _stroke.CanDragPlace;
        public GridStrokeAction DragAction => _isConveyorPending ? GridStrokeAction.Place : _stroke == null ? GridStrokeAction.None : _stroke.Action;
        public string SelectedTileId => _selection != null ? _selection.SelectedTileId : _service != null ? _service.DefaultTileId : GridTileIds.Default;
        private string PreviewTileId => _isConveyorPending ? GridTileIds.Conveyor : HasActiveStroke && _stroke.Action == GridStrokeAction.Place ? _stroke.TileId : SelectedTileId;
        public bool HasConveyorPreview { get; private set; }
        public int CandidateCount { get; private set; }
        public int CandidateIndex { get; private set; }
        public ConveyorPlacementCandidate PreviewCandidate => _previewCandidate;
        public bool CanStartFromPreview => HasConveyorPreview && _service != null && _service.Conveyors.CanStartPath(_previewCandidate.Position);
        public event Action<PlacementCheck> OnActionFailed;
        public event Action OnPreviewChanged;

        public void Bind(GridPlacementService service, GridPlacementView view, Camera worldCamera, GridTileSelectionModel selection = null, GameEvents events = null)
        {
            Unbind();
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            _worldCamera = worldCamera != null ? worldCamera : throw new ArgumentNullException(nameof(worldCamera));
            _stroke = new GridPlacementStroke(service);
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
            _actions.AddAction("CycleConnection", InputActionType.Button, "<Keyboard>/tab").performed += OnCycleCandidate;
        }

        private static GridPos Cell(Vector2 point) => new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private bool TryGetGridPoint(out Vector2 position)
        {
            position = default;
            if (_service == null || _worldCamera == null || _view == null) return false;
            Vector2 point = _point.ReadValue<Vector2>();
            return !IsPointerOverToolbar(point) && _worldCamera.pixelRect.Contains(point)
                && _view.TryGetGridPoint(_worldCamera.ScreenPointToRay(point), out position);
        }

        private void RefreshPreview()
        {
            if (_view == null) return;
            HasConveyorPreview = false;
            if (!TryGetGridPoint(out Vector2 point))
            {
                _view.HidePreview();
                OnPreviewChanged?.Invoke();
                return;
            }
            GridPos position = Cell(point);
            if (PreviewTileId != GridTileIds.Conveyor)
            {
                CandidateCount = 0;
                _hasCandidateCell = false;
                _view.ShowPreview(position, Facing, _service.CanPlace(position) == PlacementCheck.Ok, PreviewTileId);
                OnPreviewChanged?.Invoke();
                return;
            }
            HasConveyorPreview = true;
            bool canPlace = _service.CanPlace(position) == PlacementCheck.Ok;
            if (IsPathPlacement)
            {
                CandidateCount = 0;
                if (_service.Conveyors.TryGetFlow(position, out ConveyorFlow existing))
                    _previewCandidate = new ConveyorPlacementCandidate(position, _service.Conveyors.GetConnections(position), existing);
                else
                {
                    bool canAppend = _service.Conveyors.TryPredictPath(position, _stroke.PlacementFacing, _stroke.LastPathPosition, out _previewCandidate);
                    canPlace &= canAppend;
                }
            }
            else
            {
                ConveyorPlacementCandidate previous = _previewCandidate;
                bool keepSelection = _hasCandidateCell && _candidateCell == position && _candidateFacing == Facing;
                CandidateCount = _service.Conveyors.GetPlacementCandidates(position, Facing, _candidates);
                CandidateIndex = 0;
                if (keepSelection)
                    for (int index = 0; index < CandidateCount; index++)
                        if (_candidates[index].Matches(previous)) { CandidateIndex = index; break; }
                _candidateCell = position;
                _candidateFacing = Facing;
                _hasCandidateCell = true;
                if (CandidateCount > 0) _previewCandidate = _candidates[CandidateIndex];
                else if (_service.Conveyors.TryGetFlow(position, out ConveyorFlow existing))
                    _previewCandidate = new ConveyorPlacementCandidate(position, _service.Conveyors.GetConnections(position), existing);
                else _previewCandidate = new ConveyorPlacementCandidate(position, ConveyorConnections.None, ConveyorFlow.Straight(Facing));
                if (_isConveyorPending && position == _pressedCell && _hasPressedCandidate)
                {
                    _previewCandidate = _pressedCandidate;
                    canPlace &= _service.Conveyors.IsCandidateValid(_pressedCandidate);
                }
            }
            _view.ShowConveyorPreview(_previewCandidate, canPlace);
            OnPreviewChanged?.Invoke();
        }

        public bool CycleCandidate(int step)
        {
            if (!HasConveyorPreview || IsPathPlacement || CandidateCount < 2 || step == 0) return false;
            CandidateIndex = ((CandidateIndex + step) % CandidateCount + CandidateCount) % CandidateCount;
            _previewCandidate = _candidates[CandidateIndex];
            if (_isConveyorPending) { _pressedCandidate = _previewCandidate; _hasPressedCandidate = true; }
            _view.ShowConveyorPreview(_previewCandidate, _service.CanPlace(_previewCandidate.Position) == PlacementCheck.Ok);
            OnPreviewChanged?.Invoke();
            return true;
        }

        private void OnCycleCandidate(InputAction.CallbackContext context)
        {
            var keyboard = context.control.device as Keyboard;
            CycleCandidate(keyboard != null && keyboard.shiftKey.isPressed ? -1 : 1);
        }

        private void OnPoint(InputAction.CallbackContext context)
        {
            if (_isConveyorPending)
            {
                if (TryGetGridPoint(out Vector2 point))
                {
                    if (Cell(point) != _pressedCell) PromoteToPath(point);
                }
                else CancelGesture();
            }
            else if (IsDragging)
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
            if (SelectedTileId != GridTileIds.Conveyor) { BeginStroke(GridStrokeAction.Place, point); return; }
            RefreshPreview();
            _isConveyorPending = true;
            _pressedPoint = point;
            _pressedCell = Cell(point);
            _pressedFacing = Facing;
            _pressedCandidate = _previewCandidate;
            _hasPressedCandidate = CandidateCount > 0;
            RefreshPreview();
        }

        private void PromoteToPath(Vector2 point)
        {
            _isConveyorPending = false;
            _hasCandidateCell = false;
            _stroke.BeginStroke(GridStrokeAction.Place, _pressedPoint.x, _pressedPoint.y, _pressedFacing, GridTileIds.Conveyor);
            _stroke.ContinueStroke(point.x, point.y, Facing);
            RecordResult(_stroke.LastResult);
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
            if (_isConveyorPending)
            {
                if (!TryGetGridPoint(out Vector2 point)) { CancelGesture(); return; }
                if (Cell(point) != _pressedCell) PromoteToPath(point);
                else
                {
                    bool hasCandidate = _hasPressedCandidate;
                    ConveyorPlacementCandidate candidate = _pressedCandidate;
                    _isConveyorPending = false;
                    RecordResult(hasCandidate ? _service.TryPlaceCandidate(candidate, _pressedFacing) : _service.CanPlace(_pressedCell));
                }
            }
            if (HasActiveStroke && _stroke.Action == GridStrokeAction.Place) _stroke.EndStroke();
            _hasCandidateCell = false;
            RefreshPreview();
        }

        private void OnRemoveReleased(InputAction.CallbackContext context)
        {
            if (HasActiveStroke && _stroke.Action == GridStrokeAction.Remove) _stroke.EndStroke();
            RefreshPreview();
        }

        private void CancelGesture()
        {
            _isConveyorPending = false;
            _hasCandidateCell = false;
            HasConveyorPreview = false;
            CandidateCount = 0;
            if (_stroke != null) _stroke.EndStroke();
            if (_view != null) _view.HidePreview();
            OnPreviewChanged?.Invoke();
        }

        public bool IsPointerOverToolbar(Vector2 point)
            => _toolbarRect != null && _toolbarRect.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_toolbarRect, point, null);

        private void OnSelectionChanged(GridTileDefinition definition) { _hasCandidateCell = false; RefreshPreview(); }
        private void OnObjectChanged(GridPlacement placement) => RefreshPreview();
        private void OnPositionChanged(GridPos position) => RefreshPreview();

        private void OnRotate(InputAction.CallbackContext context)
        {
            var keyboard = context.control.device as Keyboard;
            if (keyboard != null && keyboard.shiftKey.isPressed)
            {
                if (TryGetGridPoint(out Vector2 point)) RecordResult(_service.TryRotate(Cell(point)));
            }
            else
            {
                Facing = Facing.RotateCW();
                _hasCandidateCell = false;
                if (_isConveyorPending)
                {
                    _hasPressedCandidate = false;
                    _pressedFacing = Facing;
                    RefreshPreview();
                    if (CandidateCount > 0) { _pressedCandidate = _previewCandidate; _hasPressedCandidate = true; }
                }
            }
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
