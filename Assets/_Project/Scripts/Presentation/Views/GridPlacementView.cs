using System;
using System.Collections.Generic;
using Mosaic.Core;
using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>Core의 배치 이벤트를 미리 배치된 오브젝트의 위치·방향·활성 상태로 표현한다.</summary>
    public sealed class GridPlacementView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private const float QuarterTurnDegrees = 90f;

        [SerializeField] private GridPlacementConfig _config;
        [SerializeField] private Transform[] _objects;
        [SerializeField] private Transform _preview;
        [SerializeField] private Renderer[] _previewRenderers;
        [SerializeField] private Transform[] _typedObjects;
        [SerializeField] private Transform[] _typedPreviews;

        private GameEvents _events;
        private GridPlacementMap _map;
        private MaterialPropertyBlock _previewProperties;
        private bool _hasPreviewTint;
        private bool _lastCanPlace;
        private readonly Dictionary<string, int> _typeIndices = new Dictionary<string, int>(StringComparer.Ordinal);
        private Transform[] _activeObjects;
        private Renderer[][] _typePreviewRenderers;
        private Transform _currentPreview;
        private bool _hasTypedModels;
        private ConveyorConnectionService _conveyors;
        private ConveyorTileView[] _conveyorObjects;
        private ConveyorTileView _conveyorPreview;
        private Direction _previewFacing;
        private ConveyorFlowArrowView _conveyorArrow;
        private bool _hasChosenConveyorPreview;
        private ConveyorPlacementCandidate _chosenConveyorPreview;
        private GridPos? _connectionPreviewSource;
        private GridPos? _connectionPreviewTarget;
        private GridPos? _dragDirectionCell;

        public GridPlacementConfig Config => _config;
        public bool IsPreviewVisible => _currentPreview != null && _currentPreview.gameObject.activeSelf;
        public string PreviewTileId { get; private set; }
        public bool CanPlacePreview => _lastCanPlace;
        public GridPos PreviewPosition { get; private set; }
        public int ViewCapacity => _objects == null ? 0 : _objects.Length;

        public void Bind(GridPlacementMap map, GameEvents events, ConveyorConnectionService conveyors = null)
        {
            Unbind();
            if (_config == null || _preview == null || _previewRenderers == null || _previewRenderers.Length == 0)
                throw new InvalidOperationException("격자 설정과 미리보기 참조를 연결해 주세요.");
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (events == null) throw new ArgumentNullException(nameof(events));
            if (map.Width != _config.Width || map.Height != _config.Height || ViewCapacity != map.Capacity)
                throw new InvalidOperationException("격자 크기와 사전 배치 수가 다릅니다. 데모 씬을 다시 생성해 주세요.");

            for (int index = 0; index < _objects.Length; index++)
            {
                if (_objects[index] == null)
                    throw new InvalidOperationException("사전 배치 오브젝트 참조가 누락되었습니다.");
                _objects[index].gameObject.SetActive(false);
            }
            for (int index = 0; index < _previewRenderers.Length; index++)
                if (_previewRenderers[index] == null)
                    throw new InvalidOperationException("미리보기 Renderer 참조가 누락되었습니다.");

            _typeIndices.Clear();
            int typeCount = _config.TileDefinitions.Count;
            _hasTypedModels = typeCount > 0;
            if (_hasTypedModels)
            {
                if (_typedObjects == null || _typedObjects.Length != map.Capacity * typeCount
                    || _typedPreviews == null || _typedPreviews.Length != typeCount)
                    throw new InvalidOperationException("타일 종류별 사전 배치 수가 다릅니다. 선택 UI 구성 도구를 실행해 주세요.");
                _typePreviewRenderers = new Renderer[typeCount][];
                for (int typeIndex = 0; typeIndex < typeCount; typeIndex++)
                {
                    GridTileDefinition definition = _config.TileDefinitions[typeIndex];
                    if (definition == null || _typeIndices.ContainsKey(definition.Id) || _typedPreviews[typeIndex] == null)
                        throw new InvalidOperationException("타일 정의 또는 종류별 미리보기가 유효하지 않습니다.");
                    _typeIndices.Add(definition.Id, typeIndex);
                    _typedPreviews[typeIndex].gameObject.SetActive(false);
                    _typePreviewRenderers[typeIndex] = _typedPreviews[typeIndex].GetComponentsInChildren<Renderer>(true);
                    if (_typePreviewRenderers[typeIndex].Length == 0)
                        throw new InvalidOperationException("미리보기 Renderer가 없습니다: " + definition.Id);
                }
                for (int index = 0; index < _typedObjects.Length; index++)
                {
                    if (_typedObjects[index] == null) throw new InvalidOperationException("타일 종류별 모델 참조가 누락되었습니다.");
                    _typedObjects[index].gameObject.SetActive(false);
                }
            }
            _activeObjects = new Transform[map.Capacity];
            _conveyors = conveyors;
            _conveyorObjects = null;
            _conveyorPreview = null;
            _conveyorArrow = null;
            if (_hasTypedModels && _typeIndices.TryGetValue(GridTileIds.Conveyor, out int conveyorIndex))
            {
                if (_conveyors == null) throw new InvalidOperationException("컨베이어 연결 서비스가 없습니다.");
                _conveyorObjects = new ConveyorTileView[map.Capacity];
                for (int index = 0; index < map.Capacity; index++)
                {
                    _conveyorObjects[index] = _typedObjects[conveyorIndex * map.Capacity + index].GetComponent<ConveyorTileView>();
                    if (_conveyorObjects[index] == null) throw new InvalidOperationException("컨베이어 모델 컴포넌트가 없습니다.");
                }
                _conveyorPreview = _typedPreviews[conveyorIndex].GetComponent<ConveyorTileView>();
                if (_conveyorPreview == null) throw new InvalidOperationException("컨베이어 미리보기 컴포넌트가 없습니다.");
                _conveyorArrow = _conveyorPreview.GetComponentInChildren<ConveyorFlowArrowView>(true);
                if (_conveyorArrow == null) throw new InvalidOperationException("컨베이어 진행 화살표가 없습니다. 씬 구성 도구를 실행해 주세요.");
            }

            if (_hasTypedModels)
            {
                if (_config.PreviewMaterial == null) throw new InvalidOperationException("미리보기 재질을 연결해 주세요.");
                for (int typeIndex = 0; typeIndex < _typePreviewRenderers.Length; typeIndex++)
                    foreach (Renderer renderer in _typePreviewRenderers[typeIndex])
                    {
                        if (_conveyorArrow != null && renderer == _conveyorArrow.Renderer) continue;
                        var materials = new Material[renderer.sharedMaterials.Length];
                        for (int index = 0; index < materials.Length; index++) materials[index] = _config.PreviewMaterial;
                        renderer.sharedMaterials = materials;
                    }
            }

            _map = map;
            _events = events;
            if (_previewProperties == null) _previewProperties = new MaterialPropertyBlock();
            _hasPreviewTint = false;
            _events.OnGridObjectPlaced += OnGridObjectChanged;
            _events.OnGridObjectRotated += OnGridObjectChanged;
            _events.OnGridObjectRemoved += OnGridObjectRemoved;
            _events.OnConveyorConnectionsChanged += OnConveyorChanged;

            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    if (map.TryGet(new GridPos(x, y), out GridPlacement placement)) OnGridObjectChanged(placement);
            HidePreview();
        }

        public void Unbind()
        {
            if (_events != null)
            {
                _events.OnGridObjectPlaced -= OnGridObjectChanged;
                _events.OnGridObjectRotated -= OnGridObjectChanged;
                _events.OnGridObjectRemoved -= OnGridObjectRemoved;
                _events.OnConveyorConnectionsChanged -= OnConveyorChanged;
            }
            _events = null;
            _map = null;
            _conveyors = null;
            HidePreview();
        }

        public Vector3 ToWorld(GridPos position)
            => _config.Origin + new Vector3((position.X + 0.5f) * _config.CellSize, 0f,
                (position.Y + 0.5f) * _config.CellSize);

        public bool TryGetCell(Ray ray, out GridPos position)
        {
            position = default;
            if (!TryGetGridPoint(ray, out Vector2 point)) return false;
            position = new GridPos(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            return true;
        }

        public bool TryGetGridPoint(Ray ray, out Vector2 point)
        {
            point = default;
            if (_config == null) return false;
            var plane = new Plane(Vector3.up, _config.Origin);
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 offset = ray.GetPoint(distance) - _config.Origin;
            point = new Vector2(offset.x / _config.CellSize, offset.z / _config.CellSize);
            return true;
        }

        public void ShowPreview(GridPos position, Direction facing, bool canPlace)
            => ShowPreview(position, facing, canPlace, GridTileIds.Default);

        public void ShowPreview(GridPos position, Direction facing, bool canPlace, string tileId)
        {
            _hasChosenConveyorPreview = false;
            if (_preview == null) return;
            int typeIndex = _hasTypedModels ? GetTypeIndex(tileId) : 0;
            Transform target = _hasTypedModels ? _typedPreviews[typeIndex] : _preview;
            if (_currentPreview != target)
            {
                HidePreview();
                _currentPreview = target;
                _hasPreviewTint = false;
            }
            PreviewTileId = tileId;
            PreviewPosition = position;
            _previewFacing = facing;
            target.position = ToWorld(position) + Vector3.up * _config.PreviewHeight;
            target.rotation = Quaternion.Euler(0f, QuarterTurnDegrees * (int)facing, 0f);
            if (tileId == GridTileIds.Conveyor && _conveyorPreview != null)
                ApplyConveyorPreview(position, facing);
            if (!_hasPreviewTint || _lastCanPlace != canPlace)
            {
                _previewProperties.SetColor(BaseColorId, canPlace ? _config.ValidColor : _config.InvalidColor);
                Renderer[] renderers = _hasTypedModels ? _typePreviewRenderers[typeIndex] : _previewRenderers;
                for (int index = 0; index < renderers.Length; index++)
                    if (_conveyorArrow == null || renderers[index] != _conveyorArrow.Renderer)
                        renderers[index].SetPropertyBlock(_previewProperties);
                _lastCanPlace = canPlace;
                _hasPreviewTint = true;
            }
            if (!target.gameObject.activeSelf) target.gameObject.SetActive(true);
        }

        public void ShowConveyorPreview(ConveyorPlacementCandidate candidate, bool canPlace)
        {
            ShowPreview(candidate.Position, candidate.Flow.OutputSide, canPlace, GridTileIds.Conveyor);
            _hasChosenConveyorPreview = true;
            _chosenConveyorPreview = candidate;
            ApplyConveyorPreview(candidate.Position, candidate.Flow.OutputSide);
        }

        public void HidePreview()
        {
            if (_currentPreview != null && _currentPreview.gameObject.activeSelf) _currentPreview.gameObject.SetActive(false);
            if (_preview != null && _preview.gameObject.activeSelf) _preview.gameObject.SetActive(false);
        }

        public bool IsObjectVisible(GridPos position)
        {
            Transform target = GetVisibleObject(position);
            return target != null && target.gameObject.activeSelf;
        }

        public Transform GetVisibleObject(GridPos position)
            => _map != null && _map.IsInside(position) ? _activeObjects[position.Y * _map.Width + position.X] : null;

        private void OnGridObjectChanged(GridPlacement placement)
        {
            int cellIndex = placement.Position.Y * _map.Width + placement.Position.X;
            Transform target = _hasTypedModels
                ? _typedObjects[GetTypeIndex(placement.TileId) * _map.Capacity + cellIndex]
                : _objects[cellIndex];
            Transform previous = _activeObjects[cellIndex];
            if (previous != null && previous != target) previous.gameObject.SetActive(false);
            _activeObjects[cellIndex] = target;
            target.position = ToWorld(placement.Position);
            target.rotation = Quaternion.Euler(0f, QuarterTurnDegrees * (int)placement.Facing, 0f);
            if (placement.TileId == GridTileIds.Conveyor && _conveyorObjects != null)
            {
                _conveyors.TryGetFlow(placement.Position, out ConveyorFlow flow);
                ApplyConveyorModel(cellIndex, _conveyors.GetConnections(placement.Position), flow);
            }
            target.gameObject.SetActive(true);
        }

        private void OnConveyorChanged(GridPos position)
        {
            if (_map.TryGet(position, out GridPlacement placement) && placement.TileId == GridTileIds.Conveyor)
                OnGridObjectChanged(placement);
            if (_currentPreview != null && _currentPreview.gameObject.activeSelf && PreviewTileId == GridTileIds.Conveyor)
                ApplyConveyorPreview(PreviewPosition, _previewFacing);
        }

        internal void ShowDragConnection(ConveyorPlacementCandidate source, ConveyorPlacementCandidate target)
        {
            _connectionPreviewSource = source.Position;
            _connectionPreviewTarget = target.Position;
            ApplyConveyorModel(source.Position.Y * _map.Width + source.Position.X, source.Connections, source.Flow);
            ApplyConveyorModel(target.Position.Y * _map.Width + target.Position.X, target.Connections, target.Flow);
            ShowDragDirection(target);
        }

        internal void ShowDragDirection(GridPos position)
        {
            if (_conveyors.TryGetFlow(position, out ConveyorFlow flow))
                ShowDragDirection(new ConveyorPlacementCandidate(position, _conveyors.GetConnections(position), flow));
        }

        private void ShowDragDirection(ConveyorPlacementCandidate candidate)
        {
            _dragDirectionCell = candidate.Position;
            var tile = _conveyorObjects[candidate.Position.Y * _map.Width + candidate.Position.X];
            _conveyorArrow.ConfigureArrows(tile);
            tile.ApplyConnections(candidate.Connections, candidate.Flow,
                _conveyors.GetCrossingFlow(candidate.Position), showDirection: true);
        }

        internal void ClearDragConnection()
        {
            if (_map != null)
            {
                if (_connectionPreviewSource is GridPos source) OnConveyorChanged(source);
                if (_connectionPreviewTarget is GridPos target) OnConveyorChanged(target);
                if (_dragDirectionCell is GridPos directionCell && _connectionPreviewTarget != directionCell)
                    OnConveyorChanged(directionCell);
            }
            _connectionPreviewSource = null;
            _connectionPreviewTarget = null;
            _dragDirectionCell = null;
        }

        private void ApplyConveyorModel(int cellIndex, ConveyorConnections connections, ConveyorFlow flow)
        {
            var tile = _conveyorObjects[cellIndex];
            var position = new GridPos(cellIndex % _map.Width, cellIndex / _map.Width);
            var crossing = _conveyors.GetCrossingFlow(position);
            if (flow.SecondaryInputSide.HasValue || crossing.HasValue) _conveyorArrow.ConfigureArrows(tile);
            tile.ApplyConnections(connections, flow, crossing);
        }

        private void ApplyConveyorPreview(GridPos position, Direction facing)
        {
            ConveyorConnections connections;
            ConveyorFlow flow;
            if (_hasChosenConveyorPreview)
            {
                connections = _chosenConveyorPreview.Connections;
                flow = _chosenConveyorPreview.Flow;
            }
            else _conveyors.PredictPlacement(position, facing, out connections, out flow);
            _conveyorPreview.Apply(connections, flow);
            _conveyorArrow.Apply(connections, flow);
        }

        private void OnGridObjectRemoved(GridPos position)
        {
            int index = position.Y * _map.Width + position.X;
            if (_activeObjects[index] != null) _activeObjects[index].gameObject.SetActive(false);
            _activeObjects[index] = null;
        }

        private int GetTypeIndex(string tileId)
        {
            if (tileId != null && _typeIndices.TryGetValue(tileId, out int index)) return index;
            throw new InvalidOperationException("모델을 찾을 수 없는 타일 ID입니다: " + tileId);
        }

        private void OnDisable() => Unbind();
    }
}
