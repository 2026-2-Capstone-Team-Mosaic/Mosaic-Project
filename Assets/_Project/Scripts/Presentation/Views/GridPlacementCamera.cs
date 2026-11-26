using UnityEngine;
using UnityEngine.Rendering;

namespace Mosaic.Presentation
{
    /// <summary>URP 렌더 이벤트에서 화면 비율이 바뀔 때만 직교 카메라 크기를 다시 맞춘다.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class GridPlacementCamera : MonoBehaviour
    {
        [SerializeField] private GridPlacementConfig _config;
        [SerializeField, Range(0f, 0.5f)] private float _reservedBottom;

        private Camera _camera;
        private float _lastAspect = -1f;

        private void Awake() => _camera = GetComponent<Camera>();

        private void OnEnable()
        {
            _lastAspect = -1f;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            Fit();
        }

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) Fit();
        }

        private void Fit()
        {
            if (_camera == null || _config == null || !_camera.orthographic) return;
            Rect viewport = new Rect(0f, _reservedBottom, 1f, 1f - _reservedBottom);
            if (_camera.rect != viewport) _camera.rect = viewport;
            float aspect = _camera.aspect;
            if (aspect <= 0f || Mathf.Approximately(aspect, _lastAspect)) return;
            _lastAspect = aspect;

            float halfWidth = _config.Width * _config.CellSize * 0.5f;
            float halfHeight = _config.Height * _config.CellSize * 0.5f;
            Vector3 right = _camera.transform.right;
            Vector3 up = _camera.transform.up;
            float horizontalExtent = Mathf.Abs(right.x) * halfWidth + Mathf.Abs(right.z) * halfHeight;
            float verticalExtent = Mathf.Abs(up.x) * halfWidth + Mathf.Abs(up.z) * halfHeight;
            _camera.orthographicSize = Mathf.Max(verticalExtent, horizontalExtent / aspect) * _config.CameraPadding;
        }
    }
}
