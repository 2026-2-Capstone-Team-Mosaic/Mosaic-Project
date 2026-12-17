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

        private ViewContext _ctx;
        private FacilityDefinition _beltTool;
        private WarehouseEnvironmentView _environment;
        private readonly System.Collections.Generic.List<GridPos> _regions = new();
        private ConveyorTileView _beltGhost;
        private ConveyorPlacementCandidate? _preview;
        private bool _previewAllowed;
        private PlacementCheck? _reportedFailure;
        private GridPlacementStroke _stroke;
        private TransportFacilityView _directionView;
        private Transform _storageGhost;
        private Transform _storageGhostSource;
        private Renderer[] _storageGhostRenderers;

        public event Action<BuildCheck> ActionFailed;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            if (context.Session.IsPlayground && context.Grid.TryGetComponent(out _environment))
            {
                context.Selection.Changed += ExpansionChanged;
                context.Session.Expansion.Changed += ExpansionChanged;
            }
            _stroke = new GridPlacementStroke(context.Session.Placement, context.Session.Grid);
            if (worldCamera == null) worldCamera = Camera.main;
        }

        public void Unbind()
        {
            CancelGesture();
            if (_storageGhost != null) Destroy(_storageGhost.gameObject);
            if (_environment && _ctx != null)
            {
                _ctx.Selection.Changed -= ExpansionChanged;
                _ctx.Session.Expansion.Changed -= ExpansionChanged;
                _environment.Preview(null, null);
            }
            if (_beltGhost != null) Destroy(_beltGhost.gameObject);
            _preview = null;
            _ctx = null;
            _stroke = null;
        }

        private void ExpansionChanged()
        {
            _environment.Preview(null, null);
            _regions.Clear();
            if (!_ctx.Selection.Expanding) return;
            CancelGesture();
            UpdateHoverMarker(false, default);
            _regions.AddRange(_ctx.Session.Expansion.Available());
            if (_regions.Count == 0) _ctx.Selection.Clear();
        }

        private void UpdateExpansion(Vector2 cursor, bool overUI, bool confirm)
        {
            var expansion = _ctx.Session.Expansion;
            GridPos? hover = null;
            if (!overUI && worldCamera && worldCamera.pixelRect.Contains(cursor) &&
                _ctx.Grid.TryProjectPoint(worldCamera.ScreenPointToRay(cursor), out var point))
            {
                foreach (var region in _regions)
                {
                    var lo = expansion.Origin(region);
                    var hi = lo + expansion.Size(region);
                    if (point.x < lo.X || point.x >= hi.X || point.y < lo.Y || point.y >= hi.Y) continue;
                    hover = region;
                    break;
                }
            }
            _environment.Preview(hover, ghostRenderer.sharedMaterial);
            if (confirm && hover.HasValue) expansion.TryUnlock(hover.Value);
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
                return;
            }
            if (keyboard != null && (keyboard.ctrlKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed)
                && (keyboard.zKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame))
            {
                if (_stroke.IsActive) CancelGesture();
                else if (keyboard.yKey.wasPressedThisFrame || keyboard.shiftKey.isPressed)
                    _ctx.Session.Placement.Redo();
                else _ctx.Session.Placement.Undo();
                return;
            }

            if (_ctx.Selection.Expanding && _ctx.Session.IsPlayground && _environment)
            {
                if (mouse.rightButton.wasPressedThisFrame) _ctx.Selection.Clear();
                else UpdateExpansion(mouse.position.ReadValue(), overUI, mouse.leftButton.wasPressedThisFrame);
                return;
            }

            var tool = _ctx.Selection.BuildTool;
            if (_stroke.IsActive)
            {
                if (!_ctx.Session.Placement.IsBuildAllowed || tool != _beltTool)
                    CancelGesture();
                else
                    UpdateGesture(mouse, canPoint, point);
            }
            else
            {
                if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Rotate(canPoint, cell);
                if (tool == null && !overUI && mouse.leftButton.wasPressedThisFrame && worldCamera != null)
                {
                    var ray = worldCamera.ScreenPointToRay(mouse.position.ReadValue());
                    var selected = _ctx.Grid.PickFacility(ray, out var robot);
                    if (robot != null)
                    {
                        _ctx.Selection.SelectRobot(robot);
                        return;
                    }
                    if (selected == null && hasCell) selected = _ctx.Session.Grid.Get(cell);
                    if (selected is OutboundFacility && selected == _ctx.Selection.Selected)
                        _ctx.Selection.Clear();
                    else
                        _ctx.Selection.Select(selected);
                }
                else if (canPoint)
                {
                    if (tool != null && mouse.leftButton.wasPressedThisFrame) BeginBuild(tool, cell, point);
                    else if (mouse.rightButton.wasPressedThisFrame) OnRightClick(tool, point);
                    if (_stroke.IsActive) UpdateGesture(mouse, true, point);
                }
            }

            UpdateGhost(canPoint, cell, _ctx.Selection.BuildTool);
            UpdateHoverMarker(hasCell, cell);
        }

        private void BeginBuild(FacilityDefinition tool, GridPos cell, Vector2 point)
        {
            var placement = _ctx.Session.Placement;
            if (tool.Spec.TypeKey != FacilityTypeKeys.Belt)
            {
                placement.BeginEdit();
                var result = placement.TryBuild(tool.Spec, cell, _ctx.Selection.BuildFacing, out var placed);
                placement.FinishEdit();
                if (_ctx.Session.IsPlayground && result == BuildCheck.Ok && placed is StorageFacility { Container: BasicContainer })
                {
                    _ctx.Selection.SetBuildTool(null);
                    _ctx.Selection.Select(placed);
                }
                Report(result);
                return;
            }

            _beltTool = tool;
            _stroke.BeginConveyorStroke(tool.Spec, point.x, point.y, _ctx.Selection.BuildFacing);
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

        private void UpdateGesture(Mouse mouse, bool canPoint, Vector2 point)
        {
            bool removing = _stroke.Action == GridStrokeAction.Remove;
            var button = removing ? mouse.rightButton : mouse.leftButton;
            if (canPoint) _stroke.ContinueStroke(point.x, point.y, _ctx.Selection.BuildFacing);
            else _stroke.BreakSegment();

            if (_stroke.LastFailure != _reportedFailure)
            {
                _reportedFailure = _stroke.LastFailure;
                if (_reportedFailure is PlacementCheck failure) Report(ToBuildCheck(failure));
            }

            if (button.wasReleasedThisFrame || !button.isPressed)
            {
                _stroke.EndStroke();
                ResetVisuals();
            }
        }

        private void ShowDirection(TransportFacilityView view)
        {
            if (_directionView == view) return;
            if (_directionView != null) _directionView.ShowDragDirection(false);
            _directionView = view;
            if (view != null) view.ShowDragDirection(true);
        }

        private void CancelGesture()
        {
            _stroke?.CancelStroke();
            ResetVisuals();
        }

        private void ResetVisuals()
        {
            ShowDirection(null);
            _beltTool = null;
            _reportedFailure = null;
            if (_beltGhost != null) _beltGhost.gameObject.SetActive(false);
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (_storageGhost != null) _storageGhost.gameObject.SetActive(false);
        }

        private void Rotate(bool hasCell, GridPos cell)
        {
            if (_ctx.Selection.BuildTool != null) _ctx.Selection.RotateBuildFacing();
            else if (hasCell)
            {
                var placement = _ctx.Session.Placement;
                placement.BeginEdit();
                var result = placement.TryRotate(cell);
                placement.FinishEdit();
                Report(result);
            }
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
            bool belt = tool != null && tool.Spec.TypeKey == FacilityTypeKeys.Belt && tool.ConveyorVisual != null;
            if (hasCell && belt && placement.IsBuildAllowed)
                UpdateBeltGhost(tool, cell);
            else
            {
                ShowDirection(null);
                if (_beltGhost != null) _beltGhost.gameObject.SetActive(false);
            }
            bool visible = hasCell && tool != null && !belt;
            var facing = _ctx.Selection.BuildFacing;
            var center = visible ? _ctx.Grid.AreaCenter(cell, tool.Spec.SizeFor(facing), ghostHeight) : Vector3.zero;
            // 교체할 벨트에 미리보기와 방향 표시가 묻히지 않도록 띄운다.
            if (visible && tool.Spec.TypeKey == FacilityTypeKeys.Splitter && _ctx.Session.Grid.Get(cell) is BeltFacility)
                center += Vector3.up * (_ctx.Grid.CellSize * 0.4f);
            bool canBuild = visible && placement.CanBuild(tool.Spec, cell, facing) == BuildCheck.Ok;
            if (visible && ghostRenderer != null && tool.Prefab != null && tool.Prefab.PlacementModel != null)
            {
                UpdateStorageGhost(tool.Prefab.PlacementModel, center, canBuild);
                visible = false;
            }
            else if (_storageGhost != null) _storageGhost.gameObject.SetActive(false);

            if (ghost == null) return;
            ghost.gameObject.SetActive(visible);
            if (!visible) return;
            ghost.position = center;
            ghost.rotation = GridView.FacingToRotation(_ctx.Selection.BuildFacing);
            RendererTint.SetColor(ghostRenderer, canBuild ? okColor : badColor);
        }

        private void UpdateBeltGhost(FacilityDefinition tool, GridPos cell)
        {
            var placement = _ctx.Session.Placement;
            var links = placement.Conveyors;
            var target = _stroke.BlockedCell ?? cell;
            var current = _stroke.LastPathPosition ?? cell;
            var existing = _ctx.Session.Grid.Get(current);
            ShowDirection(existing is BeltFacility ? _ctx.Grid.GetView(existing) as TransportFacilityView : null);

            // 이미 놓인 칸은 실제 모델 위에 방향만 표시한다. 막힌 경우에는 원인을 해당 칸에 고정한다.
            if (!_stroke.BlockedCell.HasValue && (_stroke.IsActive || existing is BeltFacility || links.TryGetInboundOutlet(current, out _)))
            {
                if (_beltGhost != null) _beltGhost.gameObject.SetActive(false);
                return;
            }

            if (_beltGhost == null) _beltGhost = tool.CreateConveyorVisual(transform, _ctx.Grid.CellSize, preview: true);
            var preview = links.PreviewBelt(target, _ctx.Selection.BuildFacing);
            var ports = links.GetVisualConnections(target, preview.Connections, preview.Flow);
            var candidate = new ConveyorPlacementCandidate(target, ports, preview.Flow);
            bool allowed = !_stroke.BlockedCell.HasValue && placement.CanBuild(tool.Spec, target) == BuildCheck.Ok;
            if (!_preview.HasValue || !_preview.Value.Matches(candidate) || allowed != _previewAllowed)
            {
                _preview = candidate;
                _previewAllowed = allowed;
                _beltGhost.transform.position = _ctx.Grid.ToWorld(target, ghostHeight);
                _beltGhost.Apply(ports, candidate.Flow);
                _beltGhost.Tint(allowed ? okColor : badColor);
            }
            if (!_beltGhost.gameObject.activeSelf) _beltGhost.gameObject.SetActive(true);
        }

        private void UpdateStorageGhost(Transform source, Vector3 center, bool canBuild)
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
            _storageGhost.SetPositionAndRotation(center,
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
