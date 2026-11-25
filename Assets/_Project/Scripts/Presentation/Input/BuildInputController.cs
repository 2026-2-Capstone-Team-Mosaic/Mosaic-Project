using System;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 마우스/키보드 → 게임 명령 변환. 규칙 판단(설치 가능?)은 PlacementService에 묻기만 한다.
    /// 조작: 좌클릭 설치/선택, 우클릭 철거(도구 들고 있으면 도구 해제), R 회전, Esc 취소.
    /// 마우스 칸 찾기는 바닥 평면 레이캐스트(GridView.TryRaycastCell)라서 카메라가 기울어도 된다.
    /// (새 Input System 기준. 구 Input Manager를 쓰면 마우스/키 읽는 부분만 바꾸면 된다)
    /// </summary>
    /// <remarks>
    /// 이 클래스가 하지 않는 것: 돈 검사, 해금 검사, 정비 단계 검사 → 전부 PlacementService가 BuildCheck로 답한다.
    /// 그래서 규칙이 바뀌어도 이 파일은 그대로다.
    /// 지금 "고른 도구"는 SelectionModel에 있다(툴바가 바꾸고, 여기서 읽음). 툴바와 이 클래스는 서로를 모른다.
    ///
    /// 한 프레임 흐름: 마우스 아래 칸 찾기 → 미리보기(ghost) 갱신 → 키 입력(Esc, R) → UI 위가 아니면 클릭 처리.
    /// </remarks>
    public sealed class BuildInputController : MonoBehaviour, ISessionView
    {
        [Tooltip("마우스 광선을 쏠 카메라. 비우면 Camera.main")]
        [SerializeField] private Camera worldCamera;

        [Header("설치 미리보기")]
        [Tooltip("반투명 머티리얼을 쓴 납작한 큐브 등. 자식에 방향 화살표를 두면 회전도 보인다.")]
        [SerializeField] private Transform ghost;
        [Tooltip("미리보기 색을 바꿀 렌더러(설치 가능 초록 / 불가 빨강)")]
        [SerializeField] private Renderer ghostRenderer;
        [Tooltip("미리보기를 바닥에서 띄울 높이(바닥과 겹쳐 깜빡이지 않게)")]
        [SerializeField] private float ghostHeight = 0.05f;
        [SerializeField] private Color okColor = new Color(0.4f, 1f, 0.4f, 0.45f);
        [SerializeField] private Color badColor = new Color(1f, 0.3f, 0.3f, 0.45f);

        [Header("마우스를 올린 칸 표시 (선택)")]
        [SerializeField] private Transform hoverMarker;

        private ViewContext _ctx;

        /// <summary>
        /// 설치/철거 실패 이유. HudView가 구독해서 토스트로 띄운다(문구는 UiText.Check).
        /// </summary>
        public event Action<BuildCheck> ActionFailed;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            if (worldCamera == null) worldCamera = Camera.main;
        }

        public void Unbind() => _ctx = null;

        private void Update()
        {
            if (_ctx == null || Mouse.current == null) return;

            bool hasCell = TryGetHoveredCell(out var cell);
            UpdateGhost(hasCell, cell);
            UpdateHoverMarker(hasCell, cell);

            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame) _ctx.Selection.Clear();
                if (Keyboard.current.rKey.wasPressedThisFrame) Rotate(hasCell, cell);
            }

            if (!hasCell || IsPointerOverUI()) return;

            if (Mouse.current.leftButton.wasPressedThisFrame) OnLeftClick(cell);
            if (Mouse.current.rightButton.wasPressedThisFrame) OnRightClick(cell);
        }

        // 좌클릭: 도구가 없으면 "선택"(인스펙터 열기), 있으면 "설치".
        private void OnLeftClick(GridPos cell)
        {
            var tool = _ctx.Selection.BuildTool;
            if (tool == null)
            {
                _ctx.Selection.Select(_ctx.Session.Grid.Get(cell)); // 인스펙터용 선택
                return;
            }
            var result = _ctx.Session.Placement.TryBuild(tool.Spec, cell, _ctx.Selection.BuildFacing, out _);
            if (result != BuildCheck.Ok) ActionFailed?.Invoke(result);
        }

        // 우클릭: 도구를 들고 있으면 도구만 내려놓고, 아니면 철거. 빈 칸 철거는 조용히 무시(Empty는 알림 안 함).
        private void OnRightClick(GridPos cell)
        {
            if (_ctx.Selection.BuildTool != null)
            {
                _ctx.Selection.SetBuildTool(null);
                return;
            }
            var result = _ctx.Session.Placement.TryDemolish(cell, out _);
            if (result != BuildCheck.Ok && result != BuildCheck.Empty) ActionFailed?.Invoke(result);
        }

        // R: 도구를 들고 있으면 설치 방향을 돌리고, 아니면 마우스 아래 설비를 돌린다(정비 단계에서만 됨).
        private void Rotate(bool hasCell, GridPos cell)
        {
            if (_ctx.Selection.BuildTool != null) _ctx.Selection.RotateBuildFacing();
            else if (hasCell) _ctx.Session.Placement.TryRotate(cell);
        }

        private bool TryGetHoveredCell(out GridPos cell)
        {
            cell = default;
            if (worldCamera == null) return false;
            var ray = worldCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            return _ctx.Grid.TryRaycastCell(ray, out cell);
        }

        // 설치 미리보기: 도구를 들고 맵 위에 있을 때만 보이고, CanBuild 결과로 색을 바꾼다.
        // CanBuild는 검사만 하고 실제로 짓지 않아서 매 프레임 불러도 안전하다.
        private void UpdateGhost(bool hasCell, GridPos cell)
        {
            if (ghost == null) return;
            var tool = _ctx.Selection.BuildTool;
            bool visible = hasCell && tool != null;
            if (ghost.gameObject.activeSelf != visible) ghost.gameObject.SetActive(visible);
            if (!visible) return;

            ghost.position = _ctx.Grid.ToWorld(cell, ghostHeight);
            ghost.rotation = GridView.FacingToRotation(_ctx.Selection.BuildFacing);
            bool ok = _ctx.Session.Placement.CanBuild(tool.Spec, cell) == BuildCheck.Ok;
            RendererTint.SetColor(ghostRenderer, ok ? okColor : badColor);
        }

        private void UpdateHoverMarker(bool hasCell, GridPos cell)
        {
            if (hoverMarker == null) return;
            if (hoverMarker.gameObject.activeSelf != hasCell) hoverMarker.gameObject.SetActive(hasCell);
            if (hasCell) hoverMarker.position = _ctx.Grid.ToWorld(cell, 0.01f);
        }

        // 마우스가 UI 버튼 위에 있으면 클릭을 맵으로 넘기지 않는다(버튼 누르다 뒤에 설비가 지어지는 것 방지).
        private static bool IsPointerOverUI()
            => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
