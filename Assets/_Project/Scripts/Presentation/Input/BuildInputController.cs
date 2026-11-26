using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>기존 툴바와 Inspector에서 선택한 도구를 본 게임의 배치 명령으로 연결한다.</summary>
    public sealed class BuildInputController : MonoBehaviour, ISessionView
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private Transform ghost;
        [SerializeField] private Renderer ghostRenderer;
        [SerializeField] private float ghostHeight = 0.05f;
        [SerializeField] private Color okColor = new Color(0.4f, 1f, 0.4f, 0.45f);
        [SerializeField] private Color badColor = new Color(1f, 0.3f, 0.3f, 0.45f);
        [SerializeField] private Transform hoverMarker;

        private readonly ConveyorPlacementCandidate[] _candidates =
            new ConveyorPlacementCandidate[ConveyorConnectionService.MaxPlacementCandidates];
        private ViewContext _ctx;
        private FacilityDefinition _beltTool;
        private GridPlacementStroke _stroke;
        private bool _pendingPlacement;
        private bool _dragInterrupted;
        private Vector2 _pressedPoint;
        private GridPos _pressedCell;
        private ConveyorPlacementCandidate _pressedCandidate;
        private int _candidateCount;
        private int _candidateIndex;
        private GridPos _candidateCell;
        private Direction _candidateFacing;
        private ConveyorTileView _conveyorGhost;
        private FacilityDefinition _ghostTool;
        private bool? _ghostBuildable;
        private Transform _storageGhost;
        private Transform _storageGhostSource;
        private Renderer[] _storageGhostRenderers;

        public event Action<BuildCheck> ActionFailed;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            _stroke = new GridPlacementStroke(context.Session.Placement, context.Session.Grid);
            if (worldCamera == null) worldCamera = Camera.main;
        }

        public void Unbind()
        {
            CancelGesture();
            if (_conveyorGhost != null) Destroy(_conveyorGhost.gameObject);
            if (_storageGhost != null) Destroy(_storageGhost.gameObject);
            _ctx = null;
            _stroke = null;
        }

        private void OnDisable() => CancelGesture();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelGesture();
        }

        private void Update()
        {
            if (_ctx == null) return;
            var mouse = Mouse.current;
            if (mouse == null) { CancelGesture(); return; }

            bool hasCell = TryGetPoint(mouse.position.ReadValue(), out var point);
            var cell = ToCell(point);
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool canPoint = hasCell && !overUI;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                CancelGesture();
                _ctx.Selection.Clear();
            }

            var tool = _ctx.Selection.BuildTool;
            if (_pendingPlacement || _stroke.IsActive)
            {
                if (!_ctx.Session.Placement.IsBuildAllowed || tool != _beltTool)
                    CancelGesture();
                else
                    UpdateGesture(mouse, canPoint, point, cell);
            }
            else
            {
                if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Rotate(canPoint, cell);
                UpdateCandidates(canPoint, cell, tool, keyboard);
                if (canPoint)
                {
                    if (mouse.leftButton.wasPressedThisFrame) OnLeftClick(tool, cell, point);
                    else if (mouse.rightButton.wasPressedThisFrame) OnRightClick(tool, point);
                    if (_pendingPlacement && mouse.leftButton.wasReleasedThisFrame
                        || _stroke.IsActive && mouse.rightButton.wasReleasedThisFrame)
                        UpdateGesture(mouse, true, point, cell);
                }
            }

            UpdateGhost(canPoint, cell, _ctx.Selection.BuildTool);
            UpdateHoverMarker(hasCell, cell);
        }

        private void UpdateCandidates(bool hasCell, GridPos cell, FacilityDefinition tool, Keyboard keyboard)
        {
            if (!hasCell || tool == null || tool.Spec.TypeKey != FacilityTypeKeys.Belt)
            {
                _candidateCount = 0;
                _candidateIndex = 0;
                return;
            }

            var facing = _ctx.Selection.BuildFacing;
            bool keepCandidate = _candidateCount > 0 && cell == _candidateCell && facing == _candidateFacing;
            var oldCandidate = keepCandidate ? _candidates[_candidateIndex] : default;
            _candidateCount = _ctx.Session.Placement.Conveyors.GetPlacementCandidates(cell, facing, _candidates);
            _candidateCell = cell;
            _candidateFacing = facing;
            _candidateIndex = 0;
            if (keepCandidate)
                for (int i = 0; i < _candidateCount; i++)
                    if (_candidates[i].Matches(oldCandidate))
                    {
                        _candidateIndex = i;
                        break;
                    }

            if (_candidateCount > 1 && keyboard != null && keyboard.tabKey.wasPressedThisFrame)
            {
                int step = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? -1 : 1;
                _candidateIndex = (_candidateIndex + step + _candidateCount) % _candidateCount;
            }
        }

        private void OnLeftClick(FacilityDefinition tool, GridPos cell, Vector2 point)
        {
            if (tool == null)
            {
                _ctx.Selection.Select(_ctx.Session.Grid.Get(cell));
                return;
            }
            var placement = _ctx.Session.Placement;
            if (tool.Spec.TypeKey != FacilityTypeKeys.Belt)
            {
                Report(placement.TryBuild(tool.Spec, cell, _ctx.Selection.BuildFacing, out _));
                return;
            }

            var check = placement.CanBuild(tool.Spec, cell);
            bool openEnd = check == BuildCheck.Occupied && placement.Conveyors.CanStartPath(cell);
            if (check != BuildCheck.Ok && !openEnd)
            {
                Report(check);
                return;
            }
            if (openEnd && !placement.IsUnlocked(tool.Spec))
            {
                Report(BuildCheck.Locked);
                return;
            }

            _beltTool = tool;
            _pendingPlacement = true;
            _dragInterrupted = false;
            _pressedCell = cell;
            _pressedPoint = point;
            _pressedCandidate = _candidateCount > 0 ? _candidates[_candidateIndex] : default;
        }

        private void OnRightClick(FacilityDefinition tool, Vector2 point)
        {
            if (tool != null)
            {
                _ctx.Selection.SetBuildTool(null);
                return;
            }
            _beltTool = null;
            _stroke.BeginStroke(GridStrokeAction.Remove, point.x, point.y, _ctx.Selection.BuildFacing);
        }

        private void UpdateGesture(Mouse mouse, bool canPoint, Vector2 point, GridPos cell)
        {
            if (_pendingPlacement)
            {
                if (!canPoint) _dragInterrupted = true;
                if (canPoint && cell != _pressedCell && mouse.leftButton.isPressed)
                {
                    _pendingPlacement = false;
                    var start = _dragInterrupted ? point : _pressedPoint;
                    _stroke.BeginConveyorStroke(_beltTool.Spec, start.x, start.y, _ctx.Selection.BuildFacing);
                }
                else if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                {
                    if (canPoint && !_dragInterrupted && cell == _pressedCell && _pressedCandidate.Flow.InputSide != _pressedCandidate.Flow.OutputSide)
                        Report(_ctx.Session.Placement.TryBuildConveyor(_beltTool.Spec, _pressedCandidate, out _));
                    CancelGesture();
                    return;
                }
                else return;
            }

            bool removing = _stroke.Action == GridStrokeAction.Remove;
            var button = removing ? mouse.rightButton : mouse.leftButton;
            if (canPoint) _stroke.ContinueStroke(point.x, point.y, _ctx.Selection.BuildFacing);
            else _stroke.BreakSegment();

            if (button.wasReleasedThisFrame || !button.isPressed)
            {
                if (_stroke.LastFailure is PlacementCheck failure) Report(ToBuildCheck(failure));
                CancelGesture();
            }
        }

        private void CancelGesture()
        {
            _pendingPlacement = false;
            _beltTool = null;
            _stroke?.EndStroke();
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (_conveyorGhost != null) _conveyorGhost.gameObject.SetActive(false);
            if (_storageGhost != null) _storageGhost.gameObject.SetActive(false);
        }

        private void Rotate(bool hasCell, GridPos cell)
        {
            if (_ctx.Selection.BuildTool != null) _ctx.Selection.RotateBuildFacing();
            else if (hasCell) Report(_ctx.Session.Placement.TryRotate(cell));
        }

        private bool TryGetPoint(Vector2 cursor, out Vector2 point)
        {
            point = default;
            return worldCamera != null && worldCamera.pixelRect.Contains(cursor)
                && _ctx.Grid.TryRaycastGridPoint(worldCamera.ScreenPointToRay(cursor), out point);
        }

        private static GridPos ToCell(Vector2 point)
            => new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private void UpdateGhost(bool hasCell, GridPos cell, FacilityDefinition tool)
        {
            var placement = _ctx.Session.Placement;
            bool visible = hasCell && tool != null
                && (tool.Spec.TypeKey != FacilityTypeKeys.Belt || !placement.Conveyors.TryGetInboundOutlet(cell, out _));
            if (visible && tool.ConveyorVisual != null)
            {
                if (_conveyorGhost == null || _ghostTool != tool)
                {
                    if (_conveyorGhost != null) Destroy(_conveyorGhost.gameObject);
                    _conveyorGhost = tool.CreateConveyorVisual(transform, _ctx.Grid.CellSize, preview: true);
                    _ghostTool = tool;
                    _ghostBuildable = null;
                }
                var facing = _ctx.Selection.BuildFacing;
                bool ok = placement.CanBuild(tool.Spec, cell) == BuildCheck.Ok;
                ConveyorPlacementCandidate candidate;
                if (_pendingPlacement && cell == _pressedCell && _candidateCount > 0) candidate = _pressedCandidate;
                else if (_stroke.IsActive && _stroke.Action == GridStrokeAction.Place)
                {
                    var lastPosition = _stroke.LastPathPosition;
                    if (lastPosition == cell && placement.Conveyors.TryGetFlow(cell, out var placedFlow))
                    {
                        // UpdateGesture가 이 프레임의 배치를 먼저 확정한다. 이미 설치된 칸은 실제 포트를 그대로 표시한다.
                        candidate = new ConveyorPlacementCandidate(cell, placement.Conveyors.GetConnections(cell), placedFlow);
                        ok = true;
                    }
                    else
                    {
                        bool path = placement.Conveyors.TryPredictPath(cell, _stroke.PlacementFacing, lastPosition, out candidate);
                        ok &= path;
                    }
                }
                else if (placement.Conveyors.TryGetFlow(cell, out var flow))
                {
                    candidate = new ConveyorPlacementCandidate(cell, placement.Conveyors.GetConnections(cell), flow);
                    ok = placement.IsBuildAllowed && placement.IsUnlocked(tool.Spec) && placement.Conveyors.CanStartPath(cell);
                }
                else if (_candidateCount > 0 && cell == _candidateCell) candidate = _candidates[_candidateIndex];
                else candidate = new ConveyorPlacementCandidate(cell, ConveyorConnections.None, ConveyorFlow.Straight(facing));

                _conveyorGhost.gameObject.SetActive(true);
                _conveyorGhost.transform.position = _ctx.Grid.ToWorld(cell, ghostHeight);
                _conveyorGhost.Apply(placement.Conveyors.IncludeInboundPort(cell, candidate.Connections, candidate.Flow), candidate.Flow);
                if (_ghostBuildable != ok)
                {
                    _conveyorGhost.Tint(ok ? okColor : badColor);
                    _ghostBuildable = ok;
                }
                visible = false;
            }
            else if (_conveyorGhost != null) _conveyorGhost.gameObject.SetActive(false);

            if (visible && ghostRenderer != null && tool.Prefab is StorageFacilityView storage && storage.PlacementModel != null)
            {
                UpdateStorageGhost(storage.PlacementModel, cell, placement.CanBuild(tool.Spec, cell) == BuildCheck.Ok);
                visible = false;
            }
            else if (_storageGhost != null) _storageGhost.gameObject.SetActive(false);

            if (ghost == null) return;
            ghost.gameObject.SetActive(visible);
            if (!visible) return;
            ghost.position = _ctx.Grid.ToWorld(cell, ghostHeight);
            ghost.rotation = GridView.FacingToRotation(_ctx.Selection.BuildFacing);
            bool canBuild = placement.CanBuild(tool.Spec, cell) == BuildCheck.Ok;
            RendererTint.SetColor(ghostRenderer, canBuild ? okColor : badColor);
        }

        private void UpdateStorageGhost(Transform source, GridPos cell, bool canBuild)
        {
            if (_storageGhost == null || _storageGhostSource != source)
            {
                if (_storageGhost != null)
                {
                    _storageGhost.gameObject.SetActive(false);
                    Destroy(_storageGhost.gameObject);
                }
                _storageGhost = Instantiate(source, transform, false);
                _storageGhostSource = source;
                _storageGhostRenderers = _storageGhost.GetComponentsInChildren<Renderer>();
                foreach (var renderer in _storageGhostRenderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) materials[i] = ghostRenderer.sharedMaterial;
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var collider in _storageGhost.GetComponentsInChildren<Collider>())
                    collider.enabled = false;
            }
            _storageGhost.gameObject.SetActive(true);
            _storageGhost.SetPositionAndRotation(_ctx.Grid.ToWorld(cell, ghostHeight),
                GridView.FacingToRotation(_ctx.Selection.BuildFacing));
            foreach (var renderer in _storageGhostRenderers)
                RendererTint.SetColor(renderer, canBuild ? okColor : badColor);
        }

        private void UpdateHoverMarker(bool hasCell, GridPos cell)
        {
            if (hoverMarker == null) return;
            hoverMarker.gameObject.SetActive(hasCell);
            if (hasCell) hoverMarker.position = _ctx.Grid.ToWorld(cell, 0.01f);
        }

        private void Report(BuildCheck result)
        {
            if (result != BuildCheck.Ok && result != BuildCheck.Empty) ActionFailed?.Invoke(result);
        }

        private static BuildCheck ToBuildCheck(PlacementCheck result) => result switch
        {
            PlacementCheck.NotBuildPhase => BuildCheck.NotBuildPhase,
            PlacementCheck.OutOfBounds => BuildCheck.OutOfBounds,
            PlacementCheck.Occupied => BuildCheck.Occupied,
            PlacementCheck.Blocked => BuildCheck.Blocked,
            PlacementCheck.Locked => BuildCheck.Locked,
            PlacementCheck.NotEnoughMoney => BuildCheck.NotEnoughMoney,
            PlacementCheck.NotRemovable => BuildCheck.NotRemovable,
            _ => BuildCheck.InvalidConnection,
        };
    }
}
