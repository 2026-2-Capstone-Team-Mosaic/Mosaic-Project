using System;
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

        private GameEvents _events;
        private GridPlacementMap _map;
        private MaterialPropertyBlock _previewProperties;
        private bool _hasPreviewTint;
        private bool _lastCanPlace;

        public GridPlacementConfig Config => _config;
        public bool IsPreviewVisible => _preview != null && _preview.gameObject.activeSelf;
        public bool CanPlacePreview => _lastCanPlace;
        public GridPos PreviewPosition { get; private set; }
        public int ViewCapacity => _objects == null ? 0 : _objects.Length;

        public void Bind(GridPlacementMap map, GameEvents events)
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

            _map = map;
            _events = events;
            if (_previewProperties == null) _previewProperties = new MaterialPropertyBlock();
            _hasPreviewTint = false;
            _events.OnGridObjectPlaced += OnGridObjectChanged;
            _events.OnGridObjectRotated += OnGridObjectChanged;
            _events.OnGridObjectRemoved += OnGridObjectRemoved;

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
            }
            _events = null;
            _map = null;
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
        {
            if (_preview == null) return;
            PreviewPosition = position;
            _preview.position = ToWorld(position) + Vector3.up * _config.PreviewHeight;
            _preview.rotation = Quaternion.Euler(0f, QuarterTurnDegrees * (int)facing, 0f);
            if (!_hasPreviewTint || _lastCanPlace != canPlace)
            {
                _previewProperties.SetColor(BaseColorId, canPlace ? _config.ValidColor : _config.InvalidColor);
                for (int index = 0; index < _previewRenderers.Length; index++)
                    _previewRenderers[index].SetPropertyBlock(_previewProperties);
                _lastCanPlace = canPlace;
                _hasPreviewTint = true;
            }
            if (!_preview.gameObject.activeSelf) _preview.gameObject.SetActive(true);
        }

        public void HidePreview()
        {
            if (_preview != null && _preview.gameObject.activeSelf) _preview.gameObject.SetActive(false);
        }

        public bool IsObjectVisible(GridPos position)
            => _map != null && _map.IsInside(position) && _objects[position.Y * _map.Width + position.X].gameObject.activeSelf;

        private void OnGridObjectChanged(GridPlacement placement)
        {
            Transform target = _objects[placement.Position.Y * _map.Width + placement.Position.X];
            target.position = ToWorld(placement.Position);
            target.rotation = Quaternion.Euler(0f, QuarterTurnDegrees * (int)placement.Facing, 0f);
            target.gameObject.SetActive(true);
        }

        private void OnGridObjectRemoved(GridPos position)
            => _objects[position.Y * _map.Width + position.X].gameObject.SetActive(false);

        private void OnDisable() => Unbind();
    }
}
