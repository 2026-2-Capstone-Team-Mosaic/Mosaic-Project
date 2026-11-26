# 그리드 배치 데모

Unity에서 [GridPlacementDemo 씬](../Assets/_Project/Scenes/GridPlacementDemo.unity)을 열고 Play를 누르면 컨베이어와 창고를 배치할 수 있습니다. 데모는 XZ 평면의 12 × 8 그리드를 사용하며 실행 중 배치는 Play 종료 시 초기화됩니다.

| 항목 | 배치 방식 | 표시 |
|---|---|---|
| Conveyor | 클릭 또는 드래그 | 실제 연결에 따라 끝·직선·커브 모델과 진행 방향 미리보기 표시 |
| Stack | 클릭당 한 칸 | `StackWarehouseLatest.fbx` 창고 |
| Queue | 클릭당 한 칸 | `QueueStorage.fbx` 창고 |

하단 버튼으로 종류를 선택합니다. 배치 미리보기는 초록색으로 설치 가능, 빨간색으로 설치 불가를 표시합니다. 창고에는 지붕 위 진행 화살표 없이 원본 모델을 표시합니다.

## 조작 방법

- **개별 컨베이어 배치** — 빈 칸에 커서를 올리고 `Tab` / `Shift+Tab`으로 연결 후보를 순환합니다. 안내에 후보 번호, 연결 면, In/Out 방향이 표시됩니다. 같은 칸에서 왼쪽 버튼을 놓으면 선택이 확정됩니다. `No links`를 선택하면 연결 없이 설치됩니다.
- **컨베이어 드래그** — 왼쪽 버튼을 누르고 다른 칸으로 이동하면 커서가 지나간 순서대로 벨트를 잇습니다. 인접한 끝점은 자동으로 붙지 않아 나선을 그릴 수 있습니다. 기존 벨트와 연결하거나 순환 경로를 닫으려면 해당 끝점 칸을 직접 지나갑니다. 출구와 입구가 맞고 연결 여유가 있어야 합니다.
- **창고 설치** — Stack과 Queue는 좌클릭당 한 칸만 설치됩니다.
- **삭제** — 우클릭 또는 우클릭 드래그로 지나가는 칸의 타일을 제거합니다. 끊긴 벨트 끝점은 열린 상태로 남습니다.
- **회전** — `R`은 다음 배치 방향을, `Shift+R`은 커서 아래 타일의 방향을 회전합니다. 두 창고 모두 회전할 수 있습니다. 컨베이어를 드래그할 때는 이동 경로가 진행 방향을 정하며 이미 연결된 흐름은 유지됩니다.

## 데이터와 통합 지점

| 구성 | 역할 |
|---|---|
| `GridPlacementMap` / `GridPlacementService` | 데모의 그리드 점유와 배치·삭제·회전 요청 관리 |
| `GridPlacementStroke` / `GridPlacementInputController` | 입력을 클릭 확정과 경로 드래그로 변환 |
| `ConveyorConnectionService` | 개별 배치 후보를 계산하고 선택한 면이나 경로에 대해서만 연결 변경 |
| `ConveyorConnections` | 칸의 실제 연결 면을 비트 값으로 표현. 상대 칸에도 대응하는 연결을 기록 |
| `ConveyorFlow` | `InputSide`, `OutputSide`와 `GetPort(Direction)`으로 진행 방향 제공 |
| `GridPlacementView` / `ConveyorTileView` | 배치 이벤트를 모델 표시와 회전에 반영. 미리보기는 배치 프리팹을 재사용 |
| `GridPlacementConfig` / `GridTileDefinition` | 그리드 설정과 타일 ID·UI·프리팹 참조 관리 |

데모의 점유 데이터는 `GameSession.Grid`의 실제 설비 점유 데이터와 별개입니다. 통합할 때는 아래 경계를 확인하면 됩니다.

1. **배치와 철거** — 데모 입력을 실제 게임에 붙일 때, `GameSession.Placement`의 `CanBuild`, `TryBuild`, `TryDemolish`, `TryRotate`로 정비 단계·비용·해금 규칙을 적용합니다.
2. **설비 대응** — 데모의 `conveyor`, `stack`, `queue` 타일 ID를 실제 카탈로그의 `FacilitySpec`과 대응시킵니다. 현재 데모는 설치와 형태를 검증하며, 실제 물건 이동과 창고 LIFO/FIFO 동작은 시뮬레이션 쪽에 있습니다.
3. **흐름과 연결** — `TryGetFlow`로 입구·출구를 읽고, `GetConnections`로 실제 이웃 연결을 확인합니다. 끝 타일도 진행 방향을 갖지만 출구 쪽 이웃과 연결됐다는 뜻은 아닙니다. 플레이어 배치에는 후보 확정과 경로 연결 API를 사용합니다. 일반 `TryPlace`에는 기존 자동 연결 동작이 남아 있습니다.
4. **화면과 애니메이션** — 데모의 `OnGridObjectPlaced`, `OnGridObjectRemoved`, `OnGridObjectRotated`, `OnConveyorConnectionsChanged`와 실제 게임의 `FacilityPlaced` 등 설비 이벤트를 매핑합니다. `PlaybackDirection`의 `+1` / `-1`은 재생 방향을 연결하기 위한 값입니다. 모델 로컬 기준 정방향은 직선·끝에서 +Z, 커브에서 Up → Right입니다.

## 모델 위치

- [GridStack.prefab](../Assets/_Project/Prefabs/GridPlacementDemo/GridStack.prefab)
- [GridQueue.prefab](../Assets/_Project/Prefabs/GridPlacementDemo/GridQueue.prefab)
- [GridConveyor.prefab](../Assets/_Project/Prefabs/GridPlacementDemo/GridConveyor.prefab)

두 창고의 FBX 원본은 `Assets/_Project/Art/Models/Storages/`에 있습니다. 창고 모델을 바꿀 때는 프리팹의 `Model` 아래를 교체합니다. 배치와 미리보기가 같은 프리팹을 참조하며, 배치된 모델은 원본 재질을 사용합니다.

## 검증

나선 유지와 명시적인 끝점 연결을 포함해 EditMode 테스트 119개를 통과했습니다. 플레이 모드에서는 후보 선택, 클릭 확정, 진행 화살표, 회전, 드래그·삭제를 확인했습니다. 이후 창고 모델 교체 시 배치와 미리보기 메시의 일치를 검증했고, 지붕 화살표 제거 후 두 종류의 배치·미리보기 참조 194개를 확인했습니다.

```powershell
unity command test run --project-path . -- --mode editor --filter Mosaic.Tests
```

빈 데모 씬을 Play한 상태에서 다음 검증 명령을 실행할 수 있습니다.

```powershell
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.RunTileSelection
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.RunConveyor
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.RunFlowPreview
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.RunDragAndRotation
```
