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
                if (canPoint)
                {
                    if (mouse.leftButton.wasPressedThisFrame) OnLeftClick(tool, cell, point);
                    else if (mouse.rightButton.wasPressedThisFrame) OnRightClick(tool, point);
                    if (_stroke.IsActive) UpdateGesture(mouse, true, point);
                }
            }

            UpdateGhost(canPoint, cell, _ctx.Selection.BuildTool);
            UpdateHoverMarker(hasCell, cell);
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

            if (!removing)
            {
                var view = _stroke.LastPathPosition is GridPos last
                    ? _ctx.Grid.GetView(_ctx.Session.Grid.Get(last)) as TransportFacilityView : null;
                if (_directionView != view)
                {
                    if (_directionView != null) _directionView.ShowDragDirection(false);
                    _directionView = view;
                    if (view != null) view.ShowDragDirection(true);
                }
            }
            if (button.wasReleasedThisFrame || !button.isPressed)
            {
                if (_stroke.LastFailure is PlacementCheck failure) Report(ToBuildCheck(failure));
                CancelGesture();
            }
        }

        private void CancelGesture()
        {
            if (_directionView != null) _directionView.ShowDragDirection(false);
            _directionView = null;
            _beltTool = null;
            _stroke?.EndStroke();
            if (ghost != null) ghost.gameObject.SetActive(false);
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
            bool visible = hasCell && tool != null && tool.Spec.TypeKey != FacilityTypeKeys.Belt;
            var facing = _ctx.Selection.BuildFacing;
            var center = visible ? _ctx.Grid.AreaCenter(cell, tool.Spec.SizeFor(facing), ghostHeight) : Vector3.zero;
            bool canBuild = visible && placement.CanBuild(tool.Spec, cell, facing) == BuildCheck.Ok;
            if (visible && ghostRenderer != null && tool.Prefab is StorageFacilityView storage && storage.PlacementModel != null)
            {
                UpdateStorageGhost(storage.PlacementModel, center, canBuild);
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
