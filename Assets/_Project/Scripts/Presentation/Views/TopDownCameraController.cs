using UnityEngine;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 위에서 내려다보는 카메라. 바닥의 한 점(focus)을 중심으로 각도·거리를 정해 놓고 따라간다.
    /// - 이동: WASD/방향키, 가운데 버튼 드래그
    /// - 줌: 마우스 휠 (직교 카메라는 Size, 원근 카메라는 거리)
    /// - pitch 90 = 완전히 위에서(지금 웹 프로토타입 느낌), 55~65 = 살짝 기울인 공장 게임 느낌
    /// 카메라 오브젝트(Main Camera)에 붙인다.
    /// </summary>
    /// <remarks>
    /// 카메라 위치를 직접 움직이지 않고 "바라보는 점(_focus) + 각도 + 거리"로 매 프레임 다시 계산한다.
    /// 그래서 줌·회전·이동이 서로 꼬이지 않는다. ISessionView인 이유는 격자 크기를 알아야 첫 화면을 맞출 수 있어서.
    /// 시간은 Time.unscaledDeltaTime을 쓴다 → 게임이 일시정지여도 카메라는 움직인다.
    /// </remarks>
    [RequireComponent(typeof(Camera))]
    public sealed class TopDownCameraController : MonoBehaviour, ISessionView
    {
        [Header("각도")]
        [Tooltip("내려다보는 각도. 90 = 바로 위, 작을수록 비스듬히")]
        [Range(30f, 90f)] [SerializeField] private float pitch = 90f;
        [Tooltip("수평 회전 각도. 0 = 격자 위쪽(+Z)이 화면 위")]
        [SerializeField] private float yaw;

        [Header("줌")]
        [SerializeField] private float zoom = 8f;          // 직교: Size / 원근: 거리의 절반쯤
        [SerializeField] private float minZoom = 3f;
        [SerializeField] private float maxZoom = 20f;
        [SerializeField] private float zoomStep = 1f;

        [Header("이동")]
        [SerializeField] private float panSpeed = 10f;
        [SerializeField] private float dragSpeed = 0.02f;
        [Tooltip("격자 밖으로 이만큼까지는 나갈 수 있다(칸 단위)")]
        [SerializeField] private float edgeMargin = 2f;

        private Camera _camera;
        private GridView _grid;
        // 카메라가 바라보는 바닥 위 점. 이동 = 이 점을 옮기는 것.
        private Vector3 _focus;
        private Vector3 _savedFocus;
        private float _savedZoom;
        private bool _overview;
        internal Vector3 MapForward => Quaternion.Euler(0, yaw, 0) * Vector3.forward;

        public void Bind(ViewContext context)
        {
            // GameBootstrap(실행 순서 -100)의 Awake가 이 컴포넌트의 Awake보다 먼저 돌 수 있어서 여기서도 챙긴다
            if (_camera == null) _camera = GetComponent<Camera>();
            _grid = context.Grid;
            _overview = false;
            _focus = _grid.Center;
            FitToGrid();
            Apply();
        }

        public void Unbind() => _grid = null;

        private void Awake() => _camera = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (_grid == null) return;
            bool expanding = _grid.Context.Selection.Expanding;
            if (_overview != expanding)
            {
                _overview = expanding;
                if (expanding)
                {
                    _savedFocus = _focus;
                    _savedZoom = zoom;
                    _focus = _grid.AreaCenter(default, new Mosaic.Core.GridPos(_grid.Width, _grid.Height));
                    FitToGrid();
                }
                else
                {
                    _focus = _savedFocus;
                    zoom = _savedZoom;
                }
            }
            if (!_grid.Context.GameInputBlocked)
            {
                HandlePan();
                HandleZoom();
            }
            Apply();
        }

        /// <summary>격자 전체가 화면에 들어오도록 줌을 맞춘다.</summary>
        public void FitToGrid()
        {
            var half = _overview ? new Vector3(_grid.Width, 0f, _grid.Height) * (_grid.CellSize * 0.5f)
                : (_grid.OwnedMax - _grid.OwnedMin) * 0.5f;
            float sin = Mathf.Abs(MapForward.x), cos = Mathf.Abs(MapForward.z);
            float halfW = half.x * cos + half.z * sin;
            float halfH = (half.x * sin + half.z * cos) * Mathf.Sin(pitch * Mathf.Deg2Rad);
            float aspect = _camera != null ? _camera.aspect : 16f / 9f;
            // halfW and halfH already include yaw and pitch.
            float fit = Mathf.Max(halfH, halfW / aspect);
            if (_overview)
                fit += 2.7f;
            else if (_grid.Context.Session.IsPlayground)
                fit = Mathf.Max(halfH / 0.8f, (halfW + 1f) / aspect);
            else
                fit += 1f;
            zoom = Mathf.Clamp(fit, minZoom, maxZoom);
        }

        private void HandlePan()
        {
            var kb = Keyboard.current;
            var move = Vector3.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
            }

            // 카메라가 돌아가 있어도 "화면 위쪽 = 앞"이 되도록 yaw만큼 돌린다
            var yawRotation = Quaternion.Euler(0f, yaw, 0f);
            _focus += yawRotation * move * (panSpeed * Time.unscaledDeltaTime); // 시뮬 일시정지와 무관하게 unscaled

            var mouse = Mouse.current;
            if (mouse != null && mouse.middleButton.isPressed)
            {
                var d = mouse.delta.ReadValue(); // 이번 프레임 마우스 이동(픽셀)
                _focus -= yawRotation * new Vector3(d.x, 0f, d.y) * (dragSpeed * zoom * 0.1f);
            }

            // 격자 밖으로 너무 멀리 못 나가게 가두기
            float m = edgeMargin * _grid.CellSize;
            var min = _grid.OwnedMin;
            var max = _grid.OwnedMax;
            _focus.x = Mathf.Clamp(_focus.x, min.x - m, max.x + m);
            _focus.z = Mathf.Clamp(_focus.z, min.z - m, max.z + m);
        }

        // 휠 한 칸 = zoomStep. 위로 굴리면 확대(값 감소).
        private void HandleZoom()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) < 0.01f) return;
            zoom = Mathf.Clamp(zoom - Mathf.Sign(scroll) * zoomStep, minZoom, maxZoom);
        }

        // _focus에서 (pitch, yaw) 방향 반대쪽으로 물러난 곳에 카메라를 두고 _focus를 보게 한다.
        private void Apply()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            if (_camera.orthographic)
            {
                _camera.orthographicSize = zoom;
                transform.position = _focus - rotation * Vector3.forward * 50f; // 직교는 거리와 크기가 무관, 충분히 멀리
            }
            else
            {
                transform.position = _focus - rotation * Vector3.forward * (zoom * 2f);
            }
            transform.rotation = rotation;
        }
    }
}
