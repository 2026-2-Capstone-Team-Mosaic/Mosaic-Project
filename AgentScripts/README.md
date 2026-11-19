# 그리드 배치 데모

씬: `Assets/_Project/Scenes/GridPlacementDemo.unity`

Unity에서 씬을 열고 Play를 누르면 바로 조작할 수 있습니다.

- 마우스 이동: 칸에 맞춘 미리보기. 초록색은 배치 가능, 빨간색은 배치 불가입니다.
- 좌클릭 / 드래그: 지나가는 칸에 오브젝트 배치.
- 우클릭 / 드래그: 지나가는 칸의 오브젝트 삭제. 빈 칸에서는 아무것도 변경하지 않습니다.
- R: 다음 배치 방향을 시계 방향으로 90도 회전.
- Shift+R: 커서 아래 이미 배치된 타일을 시계 방향으로 90도 회전. 다음 배치 방향은 유지됩니다.

드래그가 끝날 때까지 처음 누른 버튼의 동작을 유지하며, 도중에 누른 반대 버튼으로 전환하지 않습니다. 빠른 이동은 실제 격자 좌표의 선분을 따라 보간하고, 같은 칸은 한 드래그에서 한 번만 처리합니다. R 이후 새로 지나가는 칸부터 변경된 방향으로 배치합니다. 뷰포트 밖으로 나갔다 재진입하면 이전 위치까지 선을 연결하지 않습니다. 포커스 상실·비활성화 시 드래그를 취소합니다.

정비 전용 검증 씬입니다. 운영·돈·해금·설비 동작은 기존 시뮬레이션과 별도로 유지하며, 배치는 Play 종료 시 초기화됩니다.

## 구조

- `GridPlacementMap`: 연속 배열 기반 점유 데이터.
- `GridPlacementService`: 범위·중복·배치 허용 상태 검사 후 변경하고 `GameEvents`로 알림.
- `GridPlacementStroke`: 시작 동작 고정, 경로 보간·경계 자르기·칸별 방문 세대 관리.
- `GridPlacementView`: 사전 배치된 오브젝트를 활성화·비활성화하고 XZ 좌표로 표시.
- `GridPlacementInputController`: Input System 이벤트를 명령으로 변환. Update 폴링 없음.
- `GridPlacementBootstrap`: 세션 생성, 참조 연결, 구독 수명 관리.
- `GridPlacementCamera`: 렌더링 이벤트에서 화면 비율이 바뀌면 격자 전체가 보이도록 맞춤.
- `GridPlacementConfig`: 정적 격자·미리보기 설정. 가변 점유 데이터는 저장하지 않음.

문서의 `GridPos`·`Direction`을 재사용했습니다. 배치 데모 클래스는 향후 물류 설비용 `GridMap`·`PlacementService`와 이름이 겹치지 않도록 구분합니다.

## 씬 재생성

`Assets/_Project/Data/GridPlacementDemo/GridPlacementConfig.asset`의 격자 크기·간격·원점을 바꾼 뒤에는 아래 명령으로 바닥과 사전 배치를 다시 생성합니다. 열린 씬에 미저장 변경이 있거나 Play 중이면 생성 도구가 중단합니다. 데모 씬의 수동 편집은 재생성 시 교체되며, 기존 에셋의 GUID는 유지됩니다.

```powershell
unity command script run --project-path . -- --file AgentScripts/BuildGridPlacementDemo.cs --entry BuildGridPlacementDemo.Build
```

## 검증

```powershell
unity command test run --project-path . -- --mode editor --filter Mosaic.Tests.GridPlacement
```

Play 중 `VerifyGridPlacementDemo.Run`은 가상 Input System 마우스·키보드로 입력과 화면 반영, 재활성화, 좌표 변환, 오브젝트 재사용을 확인합니다. 실제 OS 입력이나 화면 캡처를 사용하지 않습니다. 빈 맵에서 시작하며, 성공 후 렌더링 확인을 위해 예제 배치 18개를 남깁니다. Play를 종료하면 사라집니다.

```powershell
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.Run
```

드래그·회전·포커스 상실·재활성화 입력 검증은 다음 명령으로 실행합니다. 검증 후 맵을 빈 상태로 되돌립니다.

```powershell
unity command script run --project-path . -- --file AgentScripts/VerifyGridPlacementDemo.cs --entry VerifyGridPlacementDemo.RunDragAndRotation
```
