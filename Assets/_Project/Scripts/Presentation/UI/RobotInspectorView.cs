using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Mosaic.Presentation.PathfindingMinimapView;

namespace Mosaic.Presentation
{
    // InspectorView와 같은 세션 수명. 하나의 패널을 모든 로봇이 공유한다.
    internal sealed class RobotInspectorView
    {
        private readonly ViewContext _ctx;
        private readonly StorageInspectorView _icons;
        private readonly RectTransform _canvas, _panel;
        private readonly TMP_FontAsset _font;
        private readonly bool _ownsTheme;
        private readonly UiTheme _theme;
        private readonly PathfindingMinimapView _map;
        private readonly TMP_Text _title, _state, _order, _cargo, _target, _port;
        private readonly TMP_Text _algorithm, _mode, _count, _length, _remaining, _detail, _speed;
        private readonly Image _icon, _signal;
        private readonly Button _replay, _live;
        private TransportRobot _robot;
        private PathSearchTrace _trace, _observed;
        private bool _manual;
        private float _cursor;
        private int _speedIndex = 1;
        private static readonly float[] Speeds = { .5f, 1, 2, 4 };
        private (RobotState, int?, Item, Facility, Facility, GridPos) _info;
        private RobotState? _previousState;
        private int _previousCount = -1, _previousRemaining = -1;
        private Vector2 _size;

        public RobotInspectorView(ViewContext context, TMP_Text template, StorageInspectorView icons)
        {
            _ctx = context;
            _icons = icons;
            _font = template.font;
            _canvas = (RectTransform)template.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            var graphic = _canvas.GetComponentInChildren<ThemedGraphic>(true);
            _theme = graphic ? graphic.Theme : null;
            _ownsTheme = !_theme;
            if (_ownsTheme) _theme = ScriptableObject.CreateInstance<UiTheme>();
            _panel = new GameObject("Robot Inspector", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            _panel.SetParent(_canvas, false);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(1, 1);
            _panel.sizeDelta = new Vector2(500, 710);
            _panel.GetComponent<Image>().color = _theme.panel;


            // 차체, 센서, 바퀴를 UI 도형으로 조합한다.
            var yellow = _theme.hazard;
            Box("Body", 18, 26, 46, 19, yellow);
            Box("Roof", 25, 18, 32, 12, yellow);
            Box("Sensor", 29, 21, 24, 6, _theme.panel);
            for (int i = 0; i < 2; i++)
            {
                Box("Tyre", 21 + i * 26, 37, 14, 13, _theme.panel);
                Box("Wheel", 24 + i * 26, 40, 8, 8, yellow);
            }
            _title = Label("Robot", 76, 7, 200, 50, 27, true);
            _signal = Box("Signal", 290, 27, 10, 10, _theme.good);
            _state = Label("State", 309, 8, 135, 48, 18, true);
            Control("×", 450, 10, 38, 42, context.Selection.Clear, out var close);
            close.fontSizeMax = 27;

            Box("Job", 12, 64, 476, 144, _theme.panel2);
            _order = Row(0, "처리 주문");
            _cargo = Row(1, "운반 상품");
            _icon = Box("Cargo", 175, 104, 28, 28, Color.white);
            _icon.preserveAspect = true;
            _target = Row(2, "목적지");
            _port = Row(3, "출고구");
            Box("Rule", 12, 218, 476, 2, _theme.rule);
            Label("길찾기 현황", 18, 223, 133, 42, 22, true);
            Box("Badge", 153, 231, 74, 27, yellow);
            _algorithm = Label("Algorithm", 156, 230, 68, 28, 17, true, true);
            _algorithm.color = _theme.hazardInk;
            _mode = Label("Playback", 238, 223, 244, 42, 18, true);
            _mode.alignment = TextAlignmentOptions.MidlineRight;
            Box("Stats", 12, 268, 476, 44, _theme.panel2);
            _count = Stat(0, "탐색한 칸");
            _length = Stat(1, "경로 길이");
            _remaining = Stat(2, "남은 거리");

            var frame = Box("Map", 15, 322, 470, 246, _theme.panel);
            var image = new GameObject("Grid", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(frame.transform, false);
            image.raycastTarget = false;
            _map = new PathfindingMinimapView(image, context.Session);
            Key(18, "로봇", Robot);
            Key(91, "목적지", Goal);
            Key(175, "탐색 완료", Visited);
            Key(281, "탐색 대기", Pending);
            Key(387, "이동 경로", Path);
            _detail = Label("Detail", 17, 606, 466, 32, 15, false, true);
            _detail.color = _theme.muted;
            _replay = Control("탐색 다시 보기", 16, 649, 228, 44, Replay, out _);
            _live = Control("실시간 복귀", 255, 649, 130, 44, Live, out _);
            Control("1×", 396, 649, 88, 44, CycleSpeed, out _speed);
            _panel.gameObject.SetActive(false);
        }

        private RectTransform Rect(string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(_panel, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private Image Box(string name, float x, float y, float w, float h, Color color)
        {
            var image = Rect(name, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TMP_Text Label(string text, float x, float y, float w, float h, float size,
                               bool bold = false, bool center = false)
        {
            var label = Rect(text, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = _font;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = 11;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            label.color = _theme.ink;
            label.text = text;
            return label;
        }

        private TMP_Text Row(int i, string name)
        {
            int y = 64 + 36 * i;
            if (i > 0) Box("Rule", 22, y, 456, 1, _theme.rule);
            Label(name, 26, y, 136, 36, 18).color = _theme.muted;
            return Label("-", i == 1 ? 212 : 176, y, 260, 36, 19, true);
        }

        private TMP_Text Stat(int i, string name)
        {
            int x = 13 + 158 * i;
            if (i > 0) Box("Rule", x, 276, 1, 28, _theme.rule);
            Label(name, x + 11, 268, 76, 44, 16).color = _theme.muted;
            return Label("-", x + 87, 268, 65, 44, 19, true, true);
        }

        private void Key(int x, string text, Color color)
        {
            Box(text, x, 584, 16, 16, color);
            Label(text, x + 23, 576, 78, 32, 16);
        }

        private Button Control(string text, int x, int y, int w, int h,
                               UnityEngine.Events.UnityAction click, out TMP_Text caption)
        {
            var bg = Box(text, x, y, w, h, _theme.panel2);
            bg.raycastTarget = true;
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = _theme.muted;
            outline.useGraphicAlpha = true;
            outline.effectDistance = new Vector2(1, -1);
            var button = bg.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.disabledColor = new Color(.65f, .65f, .65f, 1);
            colors.highlightedColor = _theme.hazard;
            button.colors = colors;
            button.targetGraphic = bg;
            button.onClick.AddListener(click);
            caption = Label(text, x + 4, y, w - 8, h, 18, true, true);
            caption.transform.SetParent(bg.transform, false);
            caption.rectTransform.anchoredPosition = new Vector2(4, 0);
            return button;
        }

        public void Select(TransportRobot robot)
        {
            if (_robot == robot) return;
            _robot = robot;
            _panel.gameObject.SetActive(robot != null);
            _observed = null;
            _info = default;
            Begin(null, false);
            if (robot == null) return;
            _title.text = $"운반 로봇 #{robot.Number:00}";
            _algorithm.text = robot.Algorithm;
            Render();
        }

        private void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % Speeds.Length;
            _speed.text = $"{Speeds[_speedIndex]}×";
        }

        private void Begin(PathSearchTrace trace, bool manual)
        {
            _trace = trace;
            _manual = manual;
            _cursor = 0;
            _previousCount = _previousRemaining = -1;
        }

        private void Replay()
        {
            if (_robot?.LastTrace != null) Begin(_robot.LastTrace, true);
        }

        private void Live()
        {
            Begin(_robot?.Target == null ? null : _robot.LastTrace, false);
            _cursor = _trace?.Cells.Count ?? 0;
        }

        private static string FacilityName(Facility facility)
        {
            if (facility == null) return "-";
            string name = facility is OutboundFacility ? "출고구" : facility.Spec.DisplayName;
            return string.IsNullOrEmpty(facility.Tag) ? $"{name} {facility.Position}" : $"{name} {facility.Tag}";
        }

        private static void SetEnabled(Button button, bool enabled)
        {
            if (button.interactable == enabled) return;
            button.interactable = enabled;
            var label = button.GetComponentInChildren<TMP_Text>();
            label.alpha = enabled ? 1f : .45f;
        }

        private void RefreshJob()
        {
            var r = _robot;
            var key = (r.State, r.OrderId, r.Cargo, r.Target, (Facility)r.Outbound, r.State == RobotState.Yielding ? r.Next : default);
            if (_info == key) return;
            _info = key;
            (_state.text, _state.color) = r.State switch
            {
                RobotState.ToOutbound => ("출고구 이동 중", _theme.typeA),
                RobotState.ToStorage => ("창고 이동 중", _theme.typeA),
                RobotState.Loading => ("적재 중", _theme.hazard),
                RobotState.Returning => ("복귀 중", _theme.good),
                RobotState.Unloading => ("하차 중", _theme.good),
                RobotState.Yielding => ("경로 양보 중", _theme.hazard),
                RobotState.Idle => ("대기 중", _theme.muted),
                _ => ("비활성", _theme.muted)
            };
            _signal.color = _state.color;
            _order.text = r.OrderId.HasValue ? $"주문 #{r.OrderId:000}" : "-";
            _port.text = FacilityName(r.Outbound);
            _target.text = r.State == RobotState.Yielding ? $"양보 위치 {r.Next}" : FacilityName(r.Target);
            _icon.sprite = r.Cargo != null && _icons ? _icons.CargoIcon : null;
            if (r.Cargo != null) _icon.color = _theme.ItemColor(r.Cargo.Type);
            _icon.enabled = _icon.sprite != null;
            _cargo.rectTransform.anchoredPosition = new Vector2(_icon.enabled ? 212 : 176, -100);
            string shape = r.Cargo?.Shape switch
            {
                ItemShape.Circle => "원", ItemShape.Square => "사각형",
                ItemShape.Triangle => "삼각형", ItemShape.Diamond => "마름모",
                ItemShape.Star => "별", ItemShape.Heart => "하트", _ => ""
            };
            _cargo.text = r.Cargo == null ? "없음" : $"{r.Cargo.Label}  {shape}";
        }

        public void Render()
        {
            if (_robot == null) return;
            var fleet = _ctx.Session.Simulation.Robots;
            if (_robot.State == RobotState.Offline || fleet.Count < _robot.Number || fleet[_robot.Number - 1] != _robot)
            {
                _ctx.Selection.Clear();
                return;
            }
            if (_size != _canvas.rect.size)
            {
                _size = _canvas.rect.size;
                float scale = Mathf.Min(_size.x * .34f / 500, Mathf.Max(.5f, (_size.y - 252) / 710));
                _panel.localScale = Vector3.one * scale;
                _panel.anchoredPosition = new Vector2(-16, -96);
            }
            RefreshJob();
            var recent = _robot.LastTrace;
            // 수동 재생은 새 배차와 분리한다. 그리드 변경·주차 시에는 폐기한다.
            if (recent == null || _trace != null && _trace.Revision != _ctx.Session.Grid.Revision)
            {
                if (_trace != null) Begin(null, false);
            }
            if (!_manual && (_observed != recent || (_trace != null && _robot.Target == null)))
                Begin(_robot.Target == null ? null : recent, false);
            _observed = recent;
            SetEnabled(_replay, recent != null);
            SetEnabled(_live, _trace != null && (_manual || _cursor < _trace.Cells.Count));
            int total = _trace?.Cells.Count ?? 0;
            _cursor = Mathf.Min(total, _cursor + Time.unscaledDeltaTime * Speeds[_speedIndex] *
                total / Mathf.Clamp(total * .012f, 1.2f, 4f));
            // 짧은 구간에서도 도착 후 적재/하차하는 동안 확정 경로를 볼 수 있다.
            if (!_manual && (_robot.State == RobotState.Loading || _robot.State == RobotState.Unloading))
                _cursor = total;
            int done = (int)_cursor;
            bool complete = done == total;
            int remaining = _robot.Remaining;
            if (_previousRemaining != remaining)
            {
                _remaining.SetText("{0}칸", remaining);
                _previousRemaining = remaining;
            }
            if (_previousCount != done || _previousState != _robot.State)
            {
                _previousState = _robot.State;
                _previousCount = done;
                _count.SetText("{0}", done);
                bool found = _trace?.Dock != null;
                _length.text = complete && found ? $"{_trace.Steps.Count}칸" : "-";
                _mode.color = complete && !_manual ? _theme.good : _theme.hazard;
                _mode.text = _trace == null ? "실시간" : !complete ? (_manual ? "다시 보기 · 기록 재생 중" : "탐색 기록 재생 중") :
                    !found ? "경로 없음" : _manual ? "다시 보기 완료" : "실시간 · 탐색 완료";
                _detail.text = _trace == null ? (_robot.State == RobotState.Yielding ? "인접 칸으로 양보 중" :
                    recent == null ? "작업 대기" : "작업 대기 · 최근 경로를 다시 볼 수 있습니다") :
                    !complete ? (found && done > _trace.DockIndex ? "목적지 발견 · 나머지 칸 탐색 중" : "작업 칸 탐색 중") :
                    _manual ? "기록 경로 표시 · 로봇 위치와 남은 거리는 실시간" :
                    found ? $"작업 칸 {_trace.Dock}  ·  전체 {total}칸 탐색 완료" : "접근할 수 있는 작업 칸이 없습니다";
            }
            var goal = _robot.State == RobotState.Yielding && !_manual ? _robot.Next : _trace?.Dock;
            _map.Draw(_robot.Position, goal, _trace, done, _manual ? _trace.Steps.Count : remaining);
        }

        public void Dispose()
        {
            _map.Dispose();
            if (_ownsTheme) Object.Destroy(_theme);
            if (_panel) Object.Destroy(_panel.gameObject);
        }
    }
}
