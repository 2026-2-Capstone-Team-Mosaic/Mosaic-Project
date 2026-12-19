using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>정비 때만 시험 경로를 재생하고 운영 중에는 실제 통과 중인 물품을 그린다.</summary>
    public sealed class HashInspectorView : FacilityInspectorPanel
    {
        [Tooltip("무채색 상자. 물건 색을 곱해 입힌다")]
        [SerializeField] private Sprite cargo;
        [SerializeField] private Sprite[] frames, gates; // Up, Right, Down, Left

        private static readonly ItemType[] Types = (ItemType[])System.Enum.GetValues(typeof(ItemType));
        private static readonly string[] Names = { "왼쪽", "직진", "오른쪽" };
        private static readonly Vector2[] Axis =
            { new(-70, 40), new(70, 40), new(70, -40), new(-70, -40) };
        private static readonly Vector2 Center = new(190, -206);
        private static readonly Color Accent = new(0.73f, 0.61f, 1f);
        private readonly Button[] _divisors = new Button[3];
        private readonly Button[] _samples = new Button[Types.Length];
        private readonly Image[] _ports = new Image[4];
        private readonly Image[] _dashes = new Image[20];
        private readonly TMP_Text[] _lines = new TMP_Text[4];
        private readonly Image[] _icons = new Image[System.Math.Max(Types.Length, 4)];
        private readonly TMP_Text[] _amounts = new TMP_Text[HashSorterFacility.OutputCount];
        private readonly Image[] _segments = new Image[HashSorterFacility.OutputCount];
        private TMP_Text _hashLabel, _status, _formula, _header, _toggle, _total;
        private RectTransform _distribution;
        private Image _frame, _gate, _cargo;
        private RectTransform _preview;
        private ViewContext _ctx;
        private HashSorterFacility _hash;
        private bool _details, _dirty;
        private int _sample;
        private float _start;
        private float PreviewTime => _ctx.Runner != null ? _ctx.Runner.PreviewTime : Time.unscaledTime;
        private (Direction facing, int divisor, int number, int total, bool edit, bool moving, bool blocked) _last;

        public void Show(ViewContext context, HashSorterFacility hash)
        {
            _ctx = context;
            _hash = hash;
            if (_frame == null) Build();
            gameObject.SetActive(true);
            _details = false;
            _sample = 0;
            _start = PreviewTime;
            _dirty = true;
            OnRectTransformDimensionsChange();
            LateUpdate();
        }

        private bool Editing => _ctx.Session.Flow.CurrentId == GamePhaseId.Build;

        private void Build()
        {
            closeButton.onClick.AddListener(() => _ctx.Selection.Clear());
            Text(transform, "<color=#BB9CFF>#</color>  해시 분류기", 20, 10, 210, 40, 24).fontStyle = FontStyles.Bold;
            _hashLabel = HeaderValue(Accent);
            Rule(59);
            _frame = Paint(transform, "Sorter", 10, 64, 360, 280, Color.white);
            for (int i = 0; i < _dashes.Length; i++)
                _dashes[i] = Paint(transform, "Path", 0, 0, 6, 2.5f, Color.white);
            _cargo = Paint(transform, "Cargo", 0, 0, 100, 90, Color.white);
            _gate = Paint(transform, "Scanner", 10, 64, 360, 280, Color.white);
            for (int i = 0; i < _ports.Length; i++)
            {
                float w = i == 3 ? 46 : 28;
                _ports[i] = Paint(transform, "Port", 0, 0, w, 28, ControlColor);
                Text(_ports[i].transform, i == 3 ? "입력" : i.ToString(), 0, 0, w, 28, 16, TextAlignmentOptions.Center);
            }
            Rule(345);
            _status = Detail("분류 상태", 349);
            Rule(388);
            Text(transform, "나누는 수", 20, 399, 140, 36, 19).color = theme.muted;
            for (int i = 0; i < 3; i++)
            {
                int value = i + 1;
                _divisors[i] = Control(transform, value.ToString(), 180 + i * 62, 398, 56, 38, () =>
                {
                    if (Editing && _hash.SetDivisor(value)) _start = PreviewTime;
                });
            }
            _formula = Detail("분류 계산", 440);
            Rule(481);
            _header = Text(transform, "", 20, 484, 340, 34, 17);
            _header.color = theme.muted;
            for (int i = 0; i < _lines.Length; i++)
            {
                var row = Text(transform, "", 20, 0, 340, 48, 18);
                var rule = Paint(row.transform, "Rule", 0, 0, 340, 1, theme.rule);
                rule.rectTransform.anchorMin = rule.rectTransform.anchorMax = Vector2.zero;
                _lines[i] = row;
                if (i < _amounts.Length)
                {
                    _amounts[i] = Text(row.transform, "", 245, 0, 95, 45, 18, TextAlignmentOptions.Right);
                    _amounts[i].color = OutputColor(i);
                }
            }
            for (int i = 0; i < _icons.Length; i++)
            {
                var icon = Paint(transform, "Item", 0, 0, 60, 58, Color.white);
                icon.preserveAspect = true;
                icon.rectTransform.pivot = new Vector2(.5f, .5f);
                _icons[i] = icon;
            }
            _distribution = Rect(transform, "Distribution", 0, 659, 380, 61);
            Text(_distribution, "누적 분류량", 20, 0, 160, 36, 19).color = theme.muted;
            _total = Text(_distribution, "", 180, 0, 180, 36, 20, TextAlignmentOptions.Right);
            Bar(_distribution, "OutputTrack", 43, theme.rule);
            for (int i = 0; i < _segments.Length; i++)
                _segments[i] = Bar(_distribution, $"Output{i}", 43, OutputColor(i));

            _preview = Rect(transform, "Preview", 20, 670, 340, 40);
            Text(_preview, "시험 번호", 0, 0, 130, 40, 19).color = theme.muted;
            for (int i = 0; i < _samples.Length; i++)
            {
                int number = (int)Types[i];
                _samples[i] = Control(_preview, number.ToString(), 100 + 40 * i, 2, 36, 36, () =>
                {
                    _sample = number;
                    _start = PreviewTime;
                });
            }
            _toggle = Control(transform, "", 20, 730, 340, 42, () =>
            {
                _details = !_details;
                _dirty = true;
            }).GetComponentInChildren<TMP_Text>(true);
        }

        private void LateUpdate()
        {
            if (_hash == null) return;
            bool edit = Editing;
            var transit = _hash.Transits.Count == 0 ? null : _hash.Transits[0];
            bool moving = transit != null;
            int number = edit ? _sample : moving ? transit.Item.Number :
                _hash.Total > 0 ? _hash.Recent[0].Number : -1;
            int output = number < 0 ? -1 : _hash.OutputIndex(number);
            var state = (_hash.Facing, _hash.Divisor, number, _hash.Total, edit, moving, _hash.Blocked);
            if (_dirty || !_last.Equals(state))
            {
                _last = state;
                _dirty = false;
                Refresh(number, output, edit, moving);
            }

            const float turn = HashSorterFacility.TurnProgress;
            // 정비 시연은 입구와 출구에 한 박자씩 쓰고, 운영 중에는 실제 운송 위치를 따른다.
            float beat = Mathf.Repeat((PreviewTime - _start) / ArrayPlayback.ArrivalSeconds, 3f);
            float progress = edit ? (beat < 1f ? beat * turn : turn + (beat - 1f) * (1f - turn))
                                  : transit?.Progress ?? 0f;
            _cargo.enabled = moving || edit && progress <= 1f;
            if (!_cargo.enabled) return;
            var point = progress < turn
                ? Vector2.Lerp(Port(3, 1.58f), Center, progress / turn)
                : Vector2.Lerp(Center, Port(output, 1.3f), (progress - turn) / (1f - turn));
            _cargo.rectTransform.anchoredPosition = point + new Vector2(-50, 55);
            bool inFront = progress < 0.28f && Axis[(int)_hash.Facing].y > 0;
            if (inFront != (_cargo.transform.GetSiblingIndex() > _gate.transform.GetSiblingIndex()))
                _cargo.transform.SetSiblingIndex(_gate.transform.GetSiblingIndex());
        }

        private Vector2 Port(int index, float length)
        {
            Direction side = index == 3 ? _hash.Facing.Opposite() : _hash.OutputSide(index);
            return Center + Axis[(int)side] * length;
        }

        private Color OutputColor(int index) => index == 0 ? theme.typeA : index == 1 ? theme.typeB : Accent;

        private void Refresh(int number, int output, bool edit, bool moving)
        {
            int divisor = _hash.Divisor;
            _hashLabel.text = $"Hash : {divisor}";
            _frame.sprite = frames[(int)_hash.Facing];
            _gate.sprite = gates[(int)_hash.Facing];
            _status.text = edit ? "미리보기" : _hash.Blocked ? "출력 막힘" : moving ? "분류 중" : "대기 중";
            _status.color = edit ? Accent : _hash.Blocked ? theme.urgent : moving ? theme.good : theme.muted;
            // 물건 번호 = 물건 종류. 상자·선·숫자를 그 물건 색으로.
            var color = number >= 0 ? theme.ItemColor((ItemType)number) : Accent;
            _cargo.sprite = cargo;
            _cargo.color = color;
            for (int i = 0; i < 3; i++)
            {
                _divisors[i].interactable = edit;
                Highlight(_divisors[i].image, i + 1 == divisor);
            }
            for (int i = 0; i < _samples.Length; i++)
                Highlight(_samples[i].image, (int)Types[i] == number);
            for (int i = 0; i < _ports.Length; i++)
            {
                var rect = _ports[i].rectTransform;
                rect.anchoredPosition = Port(i, i == 3 ? 1.96f : 1.76f) + new Vector2(-rect.sizeDelta.x / 2f, 14);
                Highlight(_ports[i], i == output, i != 3 && i >= divisor);
            }
            for (int i = 0; i < _dashes.Length; i++)
            {
                var dash = _dashes[i];
                dash.enabled = output >= 0;
                if (!dash.enabled) continue;
                var delta = i < 11 ? Port(3, 1.52f) - Center : Port(output, 1.29f) - Center;
                float ratio = i < 11 ? (i + .5f) / 11 : (i - 10.5f) / 9;
                dash.rectTransform.anchoredPosition = Center + delta * ratio + new Vector2(-3, 1.25f);
                dash.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                dash.color = color;
            }
            _formula.text = number < 0 ? $"—  %  {divisor}  =  —" :
                $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{number}</color>  %  {divisor}  =  <color=#F3BF25>{output}</color>";
            _toggle.text = _details ? "요약으로 돌아가기" : "분류 기록 보기";
            _preview.gameObject.SetActive(edit && !_details);
            _distribution.gameObject.SetActive(!edit && !_details);
            if (!edit && !_details)
            {
                _total.text = $"{_hash.Total}개";
                int offset = 0;
                for (int i = 0; i < _segments.Length; i++)
                {
                    Segment(_segments[i], _hash.Counts[i], _hash.Total, offset);
                    offset += _hash.Counts[i];
                }
            }
            _header.text = _details ? "물품<pos=75>계산<pos=278>출력" :
                edit ? "출구<pos=245>해당 품목" : "출구<pos=140>해당 품목<pos=274>처리량";
            RefreshRows(output, edit);
        }

        private void RefreshRows(int output, bool edit)
        {
            // 요약은 출력별로 묶고, 기록은 통과 순서대로 같은 상자 이미지를 재사용한다.
            float height = _details ? 49 : 46;
            int used = 0;
            for (int i = 0; i < _lines.Length; i++)
            {
                var row = _lines[i];
                bool visible = _details || i < HashSorterFacility.OutputCount;
                row.gameObject.SetActive(visible);
                if (!visible) continue;
                float y = 518 + height * i;
                row.rectTransform.anchoredPosition = new Vector2(20, -y);
                row.rectTransform.sizeDelta = new Vector2(340, height - 1);
                row.color = theme.ink;
                if (i < _amounts.Length) _amounts[i].gameObject.SetActive(!edit && !_details);
                if (_details)
                {
                    if (i < _hash.Recent.Count)
                    {
                        var pass = _hash.Recent[i];
                        ShowItem(_icons[used++], pass.Type, 36, y + height / 2, 48);
                        row.text = $"<pos=75>{pass.Number} % {pass.Divisor} = {pass.Output}<pos=278>{Names[pass.Output]}";
                    }
                    else row.text = i == 0 ? "분류 기록 없음" : "";
                    continue;
                }

                int count = 0;
                foreach (var type in Types)
                    if (_hash.OutputIndex((int)type) == i) count++;

                // N=1일 때도 6개 품목이 방향 이름과 통과 수 사이에 들어가도록 한다.
                float width = Mathf.Min(44f, (edit ? 238f : 144f) / Mathf.Max(1, count));
                float x = (edit ? 238 : 190) - (count - 1) * width / 2;
                foreach (var type in Types)
                {
                    if (_hash.OutputIndex((int)type) != i) continue;
                    ShowItem(_icons[used++], type, x, y + height / 2, width);
                    x += width;
                }
                string placeholder = i >= _hash.Divisor ? "비활성" : count == 0 ? "—" : "";
                int middle = edit ? 280 : 175;
                if (!edit) _amounts[i].text = $"{_hash.Counts[i]}개";
                row.text = $"{i}   {Names[i]}<pos={middle - 23}>{placeholder}";
                row.color = i == output ? theme.hazard : i >= _hash.Divisor ? theme.muted : theme.ink;
            }
            for (int i = used; i < _icons.Length; i++) _icons[i].enabled = false;
        }

        private void ShowItem(Image icon, ItemType type, float x, float y, float width)
        {
            icon.enabled = true;
            icon.sprite = cargo;
            icon.color = theme.ItemColor(type);
            icon.rectTransform.sizeDelta = new Vector2(width, width - 2);
            icon.rectTransform.anchoredPosition = new Vector2(x, -y);
        }
    }
}
