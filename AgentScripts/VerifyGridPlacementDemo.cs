using System;
using System.Threading.Tasks;
using Mosaic.Core;
using Mosaic.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

/// <summary>Play Mode에서 OS 입력 없이 가상 Input System 장치로 실제 액션 경로를 검증한다.</summary>
public static class VerifyGridPlacementDemo
{
    public static async Task<string> RunFlowPreview()
    {
        Require(Application.isPlaying, "Play Mode에서 실행해 주세요.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(bootstrap != null && bootstrap.Map.Count == 0, "빈 데모가 필요합니다.");
        var arrow = bootstrap.transform.Find("PlacementPreview_conveyor/FlowArrow").GetComponent<ConveyorFlowArrowView>();
        var preview = bootstrap.transform.Find("PlacementPreview_conveyor").GetComponent<ConveyorTileView>();
        Mouse mouse = InputSystem.AddDevice<Mouse>("FlowVerificationMouse");
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>("FlowVerificationKeyboard");
        int objectCount = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        try
        {
            await ClickTileButton(bootstrap, mouse, GridTileIds.Conveyor);
            Func<GridPos, Vector2> screen = position => bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(position));
            Vector2 first = screen(new GridPos(1, 1));
            Vector2 corner = screen(new GridPos(6, 1));
            Vector2 last = screen(new GridPos(6, 4));
            Move(mouse, first);
            Require(arrow.gameObject.activeInHierarchy && !arrow.IsCurved, "직선 진행 미리보기가 없습니다.");
            TapRotate(keyboard, false);
            Require(arrow.Flow.OutputSide == bootstrap.Input.Facing, "R과 진행 미리보기 방향이 다릅니다.");
            Vector3 expected = new Vector3(arrow.Flow.OutputSide.ToOffset().X, 0f, arrow.Flow.OutputSide.ToOffset().Y);
            Require(Vector3.Dot(arrow.transform.forward, expected) > 0.99f, "직선 화살표 메시 방향이 다릅니다.");
            SetMouse(mouse, first, true, false);
            SetMouse(mouse, corner, true, false);
            SetMouse(mouse, last, true, false);
            SetMouse(mouse, corner, true, false);
            SetMouse(mouse, corner, false, false);
            Require(bootstrap.Map.Count == 9, "드래그 배치 수가 다릅니다.");
            Require(bootstrap.Service.Conveyors.TryGetFlow(new GridPos(6, 1), out ConveyorFlow forward), "커브 진행 데이터가 없습니다.");
            Require(forward.InputSide == Direction.Left && forward.OutputSide == Direction.Up, "꺾이는 칸의 입구·출구가 다릅니다.");
            Require(arrow.IsCurved && arrow.Flow.Equals(forward) && preview.Flow.Equals(forward), "커브 화살표와 실제 흐름이 다릅니다.");
            Mesh forwardMesh = arrow.GetComponent<MeshFilter>().sharedMesh;
            Require(preview.PlaybackDirection == 1, "커브 정방향 재생 값이 다릅니다.");
            CheckConveyorModel(bootstrap, new GridPos(6, 1), ConveyorShape.Curve);
            ClearMap(bootstrap);

            Move(mouse, last);
            SetMouse(mouse, last, true, false);
            SetMouse(mouse, corner, true, false);
            SetMouse(mouse, first, true, false);
            SetMouse(mouse, corner, true, false);
            SetMouse(mouse, corner, false, false);
            Require(bootstrap.Service.Conveyors.TryGetFlow(new GridPos(6, 1), out ConveyorFlow reverse), "반대 커브 진행 데이터가 없습니다.");
            Require(reverse.InputSide == Direction.Up && reverse.OutputSide == Direction.Left, "반대 드래그의 입구·출구가 다릅니다.");
            Require(arrow.IsCurved && arrow.Flow.Equals(reverse) && preview.PlaybackDirection == -1,
                "같은 커브의 반대 진행과 재생 방향이 일치하지 않습니다.");
            Require(arrow.GetComponent<MeshFilter>().sharedMesh != forwardMesh, "반대 진행에도 같은 커브 화살표가 표시됩니다.");
            Require(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == objectCount,
                "진행 방향 갱신 중 오브젝트가 생성되거나 삭제되었습니다.");
            ClearMap(bootstrap);
            bootstrap.gameObject.SetActive(false);
            bootstrap.gameObject.SetActive(true);
            await ClickTileButton(bootstrap, mouse, GridTileIds.Conveyor);
            Move(mouse, first);
            Require(arrow.gameObject.activeInHierarchy, "재활성화 후 진행 화살표가 복구되지 않았습니다.");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            ClearMap(bootstrap);
            bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        }
        return "PASS: real UI/input, R preview rotation, drag-directed flow, opposite flow on same curve, matching straight/curved arrow, +1/-1 playback direction, rebind and fixed object count. Map restored empty.";
    }

    public static string ShowFlowPreview(bool isReverse)
    {
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(Application.isPlaying && bootstrap != null, "Play Mode 데모가 필요합니다.");
        bootstrap.Input.enabled = false;
        ClearMap(bootstrap);
        var stroke = new GridPlacementStroke(bootstrap.Service);
        stroke.BeginStroke(GridStrokeAction.Place, isReverse ? 2.5 : 0.5, 3.5, Direction.Right, GridTileIds.Conveyor);
        stroke.ContinueStroke(isReverse ? 0.5 : 2.5, 3.5, Direction.Right);
        stroke.EndStroke();
        stroke.BeginStroke(GridStrokeAction.Place, 3.5, isReverse ? 6.5 : 4.5, Direction.Up, GridTileIds.Conveyor);
        stroke.ContinueStroke(3.5, isReverse ? 4.5 : 6.5, Direction.Up);
        stroke.EndStroke();
        bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        bootstrap.View.ShowPreview(new GridPos(3, 3), Direction.Right, true, GridTileIds.Conveyor);
        return "Curved conveyor direction preview shown. Stop Play Mode to restore the empty scene.";
    }

    public static async Task<string> RunConveyor()
    {
        Require(Application.isPlaying, "Play Mode에서 실행해 주세요.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(bootstrap != null && bootstrap.Toolbar.ButtonCount == 3 && bootstrap.Map.Count == 0, "빈 데모와 3개 선택 버튼이 필요합니다.");
        int objectCount = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        Mouse mouse = InputSystem.AddDevice<Mouse>("ConveyorVerificationMouse");
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>("ConveyorVerificationKeyboard");
        try
        {
            await ClickTileButton(bootstrap, mouse, GridTileIds.Conveyor);
            Require(bootstrap.Map.Count == 0, "UI 선택이 벨트를 배치했습니다.");
            var icon = bootstrap.Toolbar.FindButton(GridTileIds.Conveyor).GetComponentInChildren<GridTileIconGraphic>();
            Canvas.ForceUpdateCanvases();
            Require(icon.canvasRenderer.GetMesh().vertexCount > 0, "컨베이어 아이콘이 비어 있습니다.");
            Vector2 first = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(new GridPos(1, 1)));
            Vector2 last = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(new GridPos(8, 1)));
            Vector2 bend = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(new GridPos(8, 4)));
            Move(mouse, first);
            Require(bootstrap.View.IsPreviewVisible && bootstrap.View.PreviewTileId == GridTileIds.Conveyor, "컨베이어 미리보기 선택 실패");
            TapRotate(keyboard, false);
            SetMouse(mouse, first, true, false);
            SetMouse(mouse, last, true, false);
            SetMouse(mouse, bend, true, false);
            SetMouse(mouse, bend, false, false);
            Require(bootstrap.Map.Count == 11, "컨베이어 드래그 중간 칸이 누락되었습니다.");
            CheckConveyorModel(bootstrap, new GridPos(1, 1), ConveyorShape.End);
            CheckConveyorModel(bootstrap, new GridPos(4, 1), ConveyorShape.Straight);
            CheckConveyorModel(bootstrap, new GridPos(8, 1), ConveyorShape.Curve);
            CheckConveyorModel(bootstrap, new GridPos(8, 4), ConveyorShape.End);

            var waiting = new GridPos(4, 2);
            Vector2 waitingPoint = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(waiting));
            Move(mouse, waitingPoint);
            Require(bootstrap.Service.Conveyors.PredictConnections(waiting) == ConveyorConnections.None && bootstrap.Map.Count == 11,
                "미리보기가 기존 직선의 연결을 빼앗거나 상태를 바꿨습니다.");
            Click(mouse, waitingPoint, MouseButton.Left);
            Require(bootstrap.Service.Conveyors.GetConnections(new GridPos(4, 1)) == (ConveyorConnections.Left | ConveyorConnections.Right),
                "새 이웃이 기존 직선 연결을 바꿨습니다.");
            CheckConveyorModel(bootstrap, waiting, ConveyorShape.End);
            var removed = new GridPos(5, 1);
            Vector2 removedPoint = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(removed));
            Click(mouse, removedPoint, MouseButton.Right);
            Require(!bootstrap.View.IsObjectVisible(removed), "삭제된 벨트가 화면에 남았습니다.");
            Require(bootstrap.Service.Conveyors.GetConnections(new GridPos(4, 1)) == ConveyorConnections.Left,
                "삭제 후 대기 벨트에 자동으로 연결됐습니다.");
            CheckConveyorModel(bootstrap, new GridPos(4, 1), ConveyorShape.End);
            Require(bootstrap.Service.Conveyors.GetConnections(waiting) == ConveyorConnections.None, "대기 벨트에 연결이 생겼습니다.");

            var previewCell = new GridPos(4, 3);
            Vector2 previewPoint = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(previewCell));
            Move(mouse, previewPoint);
            var previewModel = bootstrap.transform.Find("PlacementPreview_conveyor").GetComponent<ConveyorTileView>();
            Require(previewModel.Connections == ConveyorConnections.Down, "미리보기의 인접 연결 방향이 다릅니다.");
            int countBeforePreview = bootstrap.Map.Count;
            Require(bootstrap.Service.Conveyors.GetConnections(waiting) == ConveyorConnections.None && bootstrap.Map.Count == countBeforePreview,
                "미리보기가 실제 연결을 변경했습니다.");
            Require(bootstrap.Input.CandidateCount >= 2, "연결 후보가 부족합니다.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            Require(bootstrap.Input.CandidateIndex == 1, "Tab 후보 전환에 실패했습니다.");
            for (int index = 0; index < bootstrap.Input.CandidateCount && bootstrap.Input.PreviewCandidate.Connections != ConveyorConnections.None; index++)
                bootstrap.Input.CycleCandidate(1);
            Require(previewModel.Connections == ConveyorConnections.None, "무연결 후보가 미리보기에 반영되지 않았습니다.");
            SetMouse(mouse, previewPoint, true, false);
            Require(bootstrap.Input.IsPlacementPending && bootstrap.Map.Count == countBeforePreview, "누를 때 설치가 확정됐습니다.");
            SetMouse(mouse, previewPoint, false, false);
            Require(bootstrap.Map.Count == countBeforePreview + 1 && bootstrap.Service.Conveyors.GetConnections(previewCell) == ConveyorConnections.None,
                "놓을 때 선택한 후보가 확정되지 않았습니다.");
            bootstrap.gameObject.SetActive(false);
            bootstrap.gameObject.SetActive(true);
            CheckConveyorModel(bootstrap, new GridPos(4, 1), ConveyorShape.End);
            await ClickTileButton(bootstrap, mouse, GridTileIds.Stack);
            await ClickTileButton(bootstrap, mouse, GridTileIds.Conveyor);
            Require(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == objectCount,
                "배치·삭제 중 씬 오브젝트가 생성되거나 파괴됐습니다.");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (!bootstrap.gameObject.activeSelf) bootstrap.gameObject.SetActive(true);
            ClearMap(bootstrap);
            bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        }
        return "PASS: real conveyor input, corner drag, shape/rotation, deletion without auto-link, Tab selection, click release confirmation and fixed object count.";
    }

    private static void CheckConveyorModel(GridPlacementBootstrap bootstrap, GridPos position, ConveyorShape shape)
    {
        Transform model = bootstrap.View.GetVisibleObject(position);
        Require(model != null && model.gameObject.activeSelf, "컨베이어가 보이지 않습니다: " + position);
        var view = model.GetComponent<ConveyorTileView>();
        Require(view != null && view.Shape == shape, "컨베이어 모델 형태가 다릅니다: " + position);
        Require(model.Find("Straight").gameObject.activeSelf == (shape == ConveyorShape.Straight)
            && model.Find("Curve").gameObject.activeSelf == (shape == ConveyorShape.Curve)
            && model.Find("End").gameObject.activeSelf == (shape == ConveyorShape.End), "컨베이어 모델 활성 상태 불일치");
        bootstrap.Map.TryGet(position, out GridPlacement placement);
        Direction facing = view.Connections.GetFacing(placement.Facing);
        Require(Quaternion.Angle(model.rotation, Quaternion.Euler(0f, (int)facing * 90f, 0f)) < 0.1f, "컨베이어 연결 방향 회전 불일치");
    }

    public static string ShowConveyorSamples()
    {
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(Application.isPlaying && bootstrap != null, "Play Mode의 데모가 필요합니다.");
        ClearMap(bootstrap);
        var stroke = new GridPlacementStroke(bootstrap.Service);
        stroke.BeginStroke(GridStrokeAction.Place, 1.5, 1.5, Direction.Up, GridTileIds.Conveyor);
        stroke.ContinueStroke(5.5, 1.5, Direction.Up);
        stroke.ContinueStroke(5.5, 3.5, Direction.Up);
        stroke.ContinueStroke(9.5, 3.5, Direction.Up);
        stroke.ContinueStroke(9.5, 6.5, Direction.Up);
        stroke.ContinueStroke(3.5, 6.5, Direction.Up);
        stroke.ContinueStroke(3.5, 4.5, Direction.Up);
        stroke.EndStroke();
        bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        bootstrap.Input.enabled = false;
        return "Conveyor sample shown for rendering; stop Play Mode to restore the empty scene.";
    }

    public static async Task<string> RunTileSelection()
    {
        Require(Application.isPlaying, "Play Mode에서 실행해 주세요.");
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(bootstrap != null && bootstrap.Map.Count == 0 && bootstrap.Toolbar.ButtonCount == 3, "빈 맵과 세 종류의 버튼이 필요합니다.");
        Require(!bootstrap.TileSelection.TrySelect("box") && bootstrap.Toolbar.FindButton("box") == null, "Box 선택 항목이 남아 있습니다.");
        Mouse mouse = InputSystem.AddDevice<Mouse>("TileSelectionVerificationMouse");
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>("TileSelectionVerificationKeyboard");
        try
        {
            foreach (string id in new[] { GridTileIds.Stack, GridTileIds.Queue })
            {
                await ClickTileButton(bootstrap, mouse, id);
                var firstCell = new GridPos(2, 2);
                var lastCell = new GridPos(7, 2);
                Vector2 first = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(firstCell));
                Vector2 last = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(lastCell));
                Move(mouse, first);
                Require(bootstrap.View.PreviewTileId == id && bootstrap.View.IsPreviewVisible, "타일 미리보기 선택 실패");
                SetMouse(mouse, first, true, false);
                SetMouse(mouse, last, true, false);
                Require(!bootstrap.Input.IsDragging && bootstrap.Map.Count == 1, "Stack 또는 Queue가 드래그 배치됐습니다.");
                Require(bootstrap.Map.TryGet(firstCell, out GridPlacement placed) && placed.TileId == id, "최초 클릭 종류 저장 실패");
                SetMouse(mouse, last, false, false);
                Click(mouse, last, MouseButton.Left);
                Require(bootstrap.Map.Count == 2, "버튼을 놓고 새로 클릭해도 배치하지 못합니다.");
                Transform visible = bootstrap.View.GetVisibleObject(firstCell);
                Require(visible.Find("Model") != null, "교체 가능한 Model 자식이 없습니다.");
                Transform preview = bootstrap.transform.Find("PlacementPreview_" + id);
                CompareModelMeshes(bootstrap.TileSelection.Selected.Prefab.transform, visible);
                CompareModelMeshes(bootstrap.TileSelection.Selected.Prefab.transform, preview);
                Move(mouse, first);
                Direction oldFacing = placed.Facing;
                TapRotate(keyboard, true);
                bootstrap.Map.TryGet(firstCell, out GridPlacement rotated);
                Require(rotated.Facing == oldFacing.RotateCW() && rotated.TileId == id, "Stack 또는 Queue 회전 실패");
                SetMouse(mouse, first, false, true);
                SetMouse(mouse, last, false, true);
                SetMouse(mouse, last, false, false);
                Require(bootstrap.Map.Count == 0, "Stack 또는 Queue의 드래그 삭제 실패");
            }
            await ClickTileButton(bootstrap, mouse, GridTileIds.Conveyor);
            Vector2 start = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(new GridPos(1, 1)));
            Vector2 end = bootstrap.WorldCamera.WorldToScreenPoint(bootstrap.View.ToWorld(new GridPos(8, 1)));
            Move(mouse, start);
            SetMouse(mouse, start, true, false);
            bootstrap.TileSelection.TrySelect(GridTileIds.Stack);
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Input.IsDragging && bootstrap.Map.Count == 8 && bootstrap.View.PreviewTileId == GridTileIds.Conveyor,
                "컨베이어 드래그 또는 시작 종류 고정 실패");
            SetMouse(mouse, end, false, false);
            Require(bootstrap.View.PreviewTileId == GridTileIds.Stack, "드래그 종료 후 선택 복구 실패");
            ClearMap(bootstrap);
            var rect = (RectTransform)bootstrap.Toolbar.FindButton(GridTileIds.Queue).transform;
            Vector2 uiPoint = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Move(mouse, uiPoint);
            SetMouse(mouse, uiPoint, false, true);
            Require(!bootstrap.Input.IsDragging && bootstrap.Map.Count == 0, "UI 위에서 삭제를 시작했습니다.");
            SetMouse(mouse, uiPoint, false, false);
            bootstrap.gameObject.SetActive(false);
            bootstrap.gameObject.SetActive(true);
            await ClickTileButton(bootstrap, mouse, GridTileIds.Queue);
            Require(bootstrap.Input.SelectedTileId == GridTileIds.Queue, "재활성화 후 선택 연결 실패");
            bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (!bootstrap.gameObject.activeSelf) bootstrap.gameObject.SetActive(true);
            ClearMap(bootstrap);
            bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        }
        return "PASS: three actual UI selections, no Box, Stack/Queue click-only placement and drag removal, shared prefab meshes for preview/placement, rotation, conveyor drag/type lock, UI blocking and rebind. Map restored empty.";
    }

    private static void CompareModelMeshes(Transform prefab, Transform instance)
    {
        MeshFilter[] expected = prefab.GetComponentsInChildren<MeshFilter>(true);
        MeshFilter[] actual = instance.GetComponentsInChildren<MeshFilter>(true);
        Require(expected.Length == actual.Length, "프리팹과 표시 모델의 메시 수가 다릅니다.");
        for (int index = 0; index < expected.Length; index++)
            Require(expected[index].sharedMesh == actual[index].sharedMesh, "프리팹과 표시 모델의 메시가 다릅니다.");
    }
    private static async Task ClickTileButton(GridPlacementBootstrap bootstrap, Mouse mouse, string tileId)
    {
        Canvas.ForceUpdateCanvases();
        GridTileButtonView button = bootstrap.Toolbar.FindButton(tileId);
        Require(button != null, "선택 버튼 없음: " + tileId);
        RectTransform rect = (RectTransform)button.transform;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        Move(mouse, point);
        await Task.Delay(60);
        SetMouse(mouse, point, true, false);
        Require(!bootstrap.Input.IsDragging, "UI 버튼 클릭이 배치 드래그를 시작했습니다.");
        await Task.Delay(60);
        SetMouse(mouse, point, false, false);
        await Task.Delay(100);
        Require(bootstrap.TileSelection.SelectedTileId == tileId && button.IsSelected, "실제 UI 클릭 선택 실패: " + tileId);
        int selectedCount = 0;
        foreach (GridTileDefinition definition in bootstrap.TileSelection.Definitions)
            if (bootstrap.Toolbar.FindButton(definition.Id).IsSelected) selectedCount++;
        Require(selectedCount == 1, "선택 강조가 하나로 유지되지 않습니다.");
    }

    public static string ShowTileSamples()
    {
        var bootstrap = Object.FindFirstObjectByType<GridPlacementBootstrap>();
        Require(Application.isPlaying && bootstrap != null && bootstrap.TileSelection != null, "Play Mode의 데모 씬이 필요합니다.");
        ClearMap(bootstrap);
        string[] ids = { GridTileIds.Conveyor, GridTileIds.Stack, GridTileIds.Queue };
        for (int kind = 0; kind < ids.Length; kind++)
            for (int y = 2; y <= 3; y++)
                for (int x = 0; x < 2; x++)
                    bootstrap.Service.TryPlace(new GridPos(2 + kind * 3 + x, y), Direction.Up, ids[kind]);
        bootstrap.TileSelection.TrySelect(GridTileIds.Conveyor);
        bootstrap.Input.enabled = false;
        return "12 mixed sample models shown for rendering; input temporarily disabled until Play Mode ends.";
    }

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
            Require(bootstrap.Input.IsPlacementPending && bootstrap.Map.Count == 0, "최초 누름에서 대기 상태가 시작되지 않았습니다.");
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
            Require(original.Facing == initialFacing && newer.Facing == Direction.Left, "R이 기존 칸을 변경했거나 새 방향이 적용되지 않았습니다.");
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
            Transform visible = view.GetVisibleObject(rotationCell);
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
            Require(bootstrap.Map.Count == 0, "뷰포트 이탈 후 확정되지 않은 클릭이 배치됐습니다.");
            SetMouse(mouse, end, false, false);
            Move(mouse, first);
            SetMouse(mouse, first, true, false);
            Vector2 second = camera.WorldToScreenPoint(view.ToWorld(new GridPos(2, 1)));
            SetMouse(mouse, second, true, false);
            SetMouse(mouse, new Vector2(camera.pixelRect.xMax + 10f, camera.pixelRect.center.y), true, false);
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 3, "드래그 중 뷰포트 이탈·재진입 구간이 연결되었습니다.");
            SetMouse(mouse, end, false, false);
            ClearMap(bootstrap);

            Move(mouse, first);
            SetMouse(mouse, first, true, false);
            bootstrap.Input.SendMessage("OnApplicationFocus", false, SendMessageOptions.RequireReceiver);
            Require(!bootstrap.Input.IsDragging, "포커스 상실 시 드래그가 종료되지 않았습니다.");
            SetMouse(mouse, end, true, false);
            Require(bootstrap.Map.Count == 0, "포커스 상실 후 드래그가 계속되었습니다.");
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
            Require(bootstrap.Map.Count == 0, "재활성화가 드래그를 재개했습니다.");
            Click(mouse, end, MouseButton.Left);
            Require(bootstrap.Map.Count == 1 && view.IsObjectVisible(new GridPos(9, 1)), "재활성화 후 입력 복구 실패");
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
