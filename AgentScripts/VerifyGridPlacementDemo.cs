using System;
using Mosaic.Core;
using Mosaic.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

/// <summary>Play Mode에서 OS 입력 없이 가상 Input System 장치로 실제 액션 경로를 검증한다.</summary>
public static class VerifyGridPlacementDemo
{
    public static string RunDragAndRotation()
    {
        Require(Application.isPlaying, "Play Mode에서 실행해야 합니다.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(bootstrap != null && bootstrap.Service != null, "데모 초기화 실패");
        Require(bootstrap.Map.Count == 0, "빈 맵에서 시작해야 합니다.");
        int objectCount = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Mouse mouse = InputSystem.AddDevice<Mouse>("GridDragVerificationMouse");
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>("GridDragVerificationKeyboard");
        Camera camera = bootstrap.WorldCamera;
        GridPlacementView view = bootstrap.View;
        var start = new GridPos(1, 1);
        Vector2 first = camera.WorldToScreenPoint(view.ToWorld(start));
        Vector2 end = camera.WorldToScreenPoint(view.ToWorld(new GridPos(9, 1)));
        Vector2 bend = camera.WorldToScreenPoint(view.ToWorld(new GridPos(9, 3)));
        Vector2 back = camera.WorldToScreenPoint(view.ToWorld(new GridPos(1, 3)));
        try
        {
            Move(mouse, first);
            Direction initialFacing = bootstrap.Input.Facing;
            SetMouse(mouse, first, true, false);
            Require(bootstrap.Input.IsDragging && bootstrap.Input.DragAction == GridStrokeAction.Place, "좌클릭 드래그 시작 실패");
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 9, "빠른 드래그의 중간 칸이 누락되었습니다.");
            SetMouse(mouse, end, true, true);
            SetMouse(mouse, bend, true, true);
            Require(bootstrap.Input.DragAction == GridStrokeAction.Place && bootstrap.Map.Count == 11, "반대 버튼이 배치 동작을 바꿨습니다.");
            SetMouse(mouse, bend, true, false);
            Require(bootstrap.Input.IsDragging, "반대 버튼 해제가 드래그를 종료했습니다.");
            TapRotate(keyboard, false);
            Direction nextFacing = initialFacing.RotateCW();
            Require(bootstrap.Input.Facing == nextFacing, "드래그 중 배치 방향 회전 실패");
            SetMouse(mouse, back, true, false);
            Require(bootstrap.Map.Count == 19, "회전 후 드래그 경로 누락");
            bootstrap.Map.TryGet(start, out GridPlacement original);
            bootstrap.Map.TryGet(new GridPos(8, 3), out GridPlacement newer);
            Require(original.Facing == initialFacing && newer.Facing == nextFacing, "R이 기존 칸을 변경했거나 새 방향이 적용되지 않았습니다.");
            SetMouse(mouse, first, true, false);
            Require(bootstrap.Map.Count == 20, "되돌아오는 경로 처리 실패");
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 20, "재방문이 중복 처리되었습니다.");
            SetMouse(mouse, end, true, true);
            SetMouse(mouse, end, false, true);
            Require(!bootstrap.Input.IsDragging, "시작 버튼 해제 후 드래그가 남았습니다.");
            SetMouse(mouse, bend, false, true);
            Require(bootstrap.Map.Count == 20, "무시했던 반대 버튼이 자동으로 삭제 동작을 시작했습니다.");
            SetMouse(mouse, bend, false, false);

            Move(mouse, first);
            SetMouse(mouse, first, false, true);
            SetMouse(mouse, end, false, true);
            Require(bootstrap.Map.Count == 11, "우클릭 연속 삭제 실패");
            SetMouse(mouse, end, true, true);
            SetMouse(mouse, bend, true, true);
            Require(bootstrap.Input.DragAction == GridStrokeAction.Remove && bootstrap.Map.Count == 9, "삭제 중 반대 버튼이 배치로 전환했습니다.");
            SetMouse(mouse, bend, false, false);
            ClearMap(bootstrap);

            var rotationCell = new GridPos(5, 4);
            Vector2 rotationPoint = camera.WorldToScreenPoint(view.ToWorld(rotationCell));
            Move(mouse, rotationPoint);
            Click(mouse, rotationPoint, MouseButton.Left);
            Direction previewFacing = bootstrap.Input.Facing;
            TapRotate(keyboard, true);
            bootstrap.Map.TryGet(rotationCell, out GridPlacement rotated);
            Require(rotated.Facing == previewFacing.RotateCW() && bootstrap.Input.Facing == previewFacing && bootstrap.Map.Count == 1,
                "Shift+R이 기존 타일만 회전시키지 않았습니다.");
            Transform visible = bootstrap.transform.Find("PreplacedObjects/Object_5_4");
            Require(visible != null && Quaternion.Angle(visible.rotation, Quaternion.Euler(0f, (int)rotated.Facing * 90f, 0f)) < 0.1f,
                "기존 타일 회전이 화면에 반영되지 않았습니다.");
            for (int index = 0; index < 3; index++) TapRotate(keyboard, true);
            bootstrap.Map.TryGet(rotationCell, out rotated);
            Require(rotated.Facing == previewFacing && bootstrap.Map.Count == 1, "4회 회전 복원 실패");
            ClearMap(bootstrap);

            Move(mouse, first);
            SetMouse(mouse, first, true, false);
            SetMouse(mouse, new Vector2(camera.pixelRect.xMax + 10f, camera.pixelRect.center.y), true, false);
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 2, "뷰포트 이탈·재진입이 맵을 가로질러 연결되었습니다.");
            SetMouse(mouse, end, false, false);
            ClearMap(bootstrap);

            Move(mouse, first);
            SetMouse(mouse, first, true, false);
            bootstrap.Input.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
            Require(!bootstrap.Input.IsDragging, "포커스 상실 시 드래그가 종료되지 않았습니다.");
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 1, "포커스 상실 후 드래그가 계속되었습니다.");
            bootstrap.Input.SendMessage("OnApplicationFocus", true, SendMessageOptions.RequireReceiver);
            SetMouse(mouse, end, false, false);
            ClearMap(bootstrap);

            Move(mouse, first);
            SetMouse(mouse, first, true, false);
            bootstrap.gameObject.SetActive(false);
            Require(!bootstrap.Input.IsDragging, "비활성화 후 드래그 상태가 남았습니다.");
            SetMouse(mouse, first, false, false);
            bootstrap.gameObject.SetActive(true);
            Move(mouse, end);
            Require(bootstrap.Map.Count == 1, "재활성화가 드래그를 재개했습니다.");
            Click(mouse, end, MouseButton.Left);
            Require(bootstrap.Map.Count == 2 && view.IsObjectVisible(new GridPos(9, 1)), "재활성화 후 입력 복구 실패");
            Require(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == objectCount,
                "드래그·회전 중 오브젝트 수가 바뀌었습니다.");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (!bootstrap.gameObject.activeSelf) bootstrap.gameObject.SetActive(true);
            ClearMap(bootstrap);
        }
        return "PASS: interpolated place/remove drag, first-button lock, secondary-button release, no takeover, revisit, R during drag, Shift+R data/view rotation, four-turn wrap, viewport discontinuity, focus loss, rebind and fixed object count. Map restored empty.";
    }

    private static void SetMouse(Mouse mouse, Vector2 point, bool isLeftPressed, bool isRightPressed)
    {
        var state = new MouseState { position = point }.WithButton(MouseButton.Left, isLeftPressed).WithButton(MouseButton.Right, isRightPressed);
        InputSystem.QueueStateEvent(mouse, state);
        InputSystem.Update();
    }

    private static void TapRotate(Keyboard keyboard, bool isShiftPressed)
    {
        InputSystem.QueueStateEvent(keyboard, isShiftPressed ? new KeyboardState(Key.LeftShift, Key.R) : new KeyboardState(Key.R));
        InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
    }

    private static void ClearMap(GridPlacementBootstrap bootstrap)
    {
        for (int y = 0; y < bootstrap.Map.Height; y++)
            for (int x = 0; x < bootstrap.Map.Width; x++)
                if (bootstrap.Map.TryGet(new GridPos(x, y), out _)) bootstrap.Service.TryRemove(new GridPos(x, y));
    }

    public static string Run()
    {
        Require(Application.isPlaying, "Play Mode에서 실행해야 합니다.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(bootstrap != null && bootstrap.Service != null, "데모 초기화 실패");
        Require(bootstrap.Map.Count == 0, "빈 맵에서 검증을 시작해야 합니다.");
        int objectCount = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        GridPlacementView view = bootstrap.View;
        Camera camera = bootstrap.WorldCamera;
        var cell = new GridPos(2, 2);
        Vector2 point = camera.WorldToScreenPoint(view.ToWorld(cell));
        Require(camera.pixelRect.Contains(point), "테스트 칸이 카메라 밖에 있습니다.");
        Mouse mouse = InputSystem.AddDevice<Mouse>("GridPlacementVerificationMouse");
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>("GridPlacementVerificationKeyboard");
        try
        {
            Move(mouse, point);
            Require(view.IsPreviewVisible && view.CanPlacePreview && view.PreviewPosition == cell, "빈 칸 미리보기 실패");
            Direction expectedFacing = bootstrap.Input.Facing.RotateCW();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            Require(bootstrap.Input.Facing == expectedFacing, "R 회전 입력 실패");

            Click(mouse, point, MouseButton.Left);
            Require(bootstrap.Map.TryGet(cell, out GridPlacement placement), "좌클릭 배치 실패");
            Require(placement.Facing == expectedFacing && view.IsObjectVisible(cell), "배치 방향·화면 반영 실패");
            Require(!view.CanPlacePreview, "점유 칸의 빨간 미리보기 실패");
            Click(mouse, point, MouseButton.Left);
            Require(bootstrap.Map.Count == 1 && bootstrap.Input.LastResult == PlacementCheck.Occupied, "중복 차단 실패");

            Click(mouse, point, MouseButton.Right);
            Require(bootstrap.Map.Count == 0 && !view.IsObjectVisible(cell), "우클릭 삭제 실패");
            Click(mouse, point, MouseButton.Right);
            Require(bootstrap.Input.LastResult == PlacementCheck.Empty, "빈 칸 삭제 처리 실패");
            Click(mouse, point, MouseButton.Left);
            Require(bootstrap.Map.Count == 1 && view.IsObjectVisible(cell), "삭제 칸 재배치 실패");
            Click(mouse, point, MouseButton.Right);

            Vector2 outsideGrid = camera.WorldToScreenPoint(view.ToWorld(new GridPos(-1, 2)));
            Require(camera.pixelRect.Contains(outsideGrid), "범위 밖 테스트 좌표가 뷰포트에도 벗어났습니다.");
            Move(mouse, outsideGrid);
            Require(view.IsPreviewVisible && !view.CanPlacePreview, "격자 밖 미리보기 실패");
            Click(mouse, outsideGrid, MouseButton.Left);
            Require(bootstrap.Input.LastResult == PlacementCheck.OutOfBounds && bootstrap.Map.Count == 0, "격자 밖 배치 차단 실패");

            Vector2 outsideViewport = new Vector2(camera.pixelRect.xMax + 10f, camera.pixelRect.center.y);
            Move(mouse, outsideViewport);
            Require(!view.IsPreviewVisible, "뷰포트 밖에서 미리보기가 남습니다.");
            Click(mouse, outsideViewport, MouseButton.Left);
            Require(bootstrap.Map.Count == 0, "뷰포트 밖 클릭이 맵을 변경했습니다.");

            bootstrap.Service.IsBuildAllowed = false;
            Move(mouse, point);
            Require(!view.CanPlacePreview, "배치 금지 상태 미리보기 실패");
            Click(mouse, point, MouseButton.Left);
            Require(bootstrap.Input.LastResult == PlacementCheck.NotBuildPhase, "배치 금지 상태 입력 처리 실패");
            bootstrap.Service.IsBuildAllowed = true;

            bootstrap.gameObject.SetActive(false);
            Require(bootstrap.Service.TryPlace(cell, Direction.Up) == PlacementCheck.NotBuildPhase, "씬 비활성화 시 배치 허용 상태가 남습니다.");
            bootstrap.gameObject.SetActive(true);
            Move(mouse, point);
            Click(mouse, point, MouseButton.Left);
            Require(bootstrap.Map.Count == 1 && view.IsObjectVisible(cell), "재활성화 후 구독·입력 복구 실패");
            Click(mouse, point, MouseButton.Right);

            for (int y = 0; y < bootstrap.Map.Height; y++)
                for (int x = 0; x < bootstrap.Map.Width; x++)
                {
                    var position = new GridPos(x, y);
                    Ray ray = camera.ScreenPointToRay(camera.WorldToScreenPoint(view.ToWorld(position)));
                    Require(view.TryGetCell(ray, out GridPos actual) && actual == position, "좌표 변환 실패: " + position);
                }
            Require(view.TryGetCell(new Ray(view.Config.Origin + new Vector3(-0.01f, 10f, 0.1f), Vector3.down), out GridPos negative)
                && negative.X == -1, "음수 좌표가 0번 칸으로 잘못 변환됩니다.");
            Require(!view.TryGetCell(new Ray(Vector3.up, Vector3.right), out _), "바닥과 평행한 광선 처리 실패");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
        }

        for (int x = 2; x <= 8; x++)
        {
            bootstrap.Service.TryPlace(new GridPos(x, 2), Direction.Right);
            bootstrap.Service.TryPlace(new GridPos(x, 5), Direction.Left);
        }
        for (int y = 3; y <= 4; y++)
        {
            bootstrap.Service.TryPlace(new GridPos(8, y), Direction.Up);
            bootstrap.Service.TryPlace(new GridPos(2, y), Direction.Down);
        }
        view.ShowPreview(new GridPos(6, 4), Direction.Up, true);
        Require(bootstrap.Map.Count == 18, "검증용 배치 수가 일치하지 않습니다.");
        Require(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == objectCount,
            "배치·삭제 중 오브젝트 수가 변경되었습니다.");
        return "PASS: Input actions, rotation, placement, duplicate rejection, removal, re-placement, bounds, viewport, build lock, rebind, all-cell coordinates, fixed object count. 18 sample objects remain for capture; stop Play Mode to restore the empty scene.";
    }

    private static void Move(Mouse mouse, Vector2 point)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
        InputSystem.Update();
    }

    private static void Click(Mouse mouse, Vector2 point, MouseButton button)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(button));
        InputSystem.Update();
        InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
        InputSystem.Update();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
