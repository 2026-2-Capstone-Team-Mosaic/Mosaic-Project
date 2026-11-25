using System.Text;
using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 오른쪽 인스펙터: 선택한 설비의 속을 보여 준다.
    /// - 창고: 꺼내질 순서대로 물건 목록 (큐=앞부터, 스택=위부터, 힙=배열 순서)
    /// - 출고구: 마지막 순서 위반 이유
    /// - 조건 분류기: 기준값 슬라이더 (정비 단계에서만)
    /// 설비 종류가 늘면 Describe의 분기 대신 "설비별 인스펙터 섹션" 클래스로 나누는 걸 추천.
    /// </summary>
    public sealed class InspectorView : MonoBehaviour, ISessionView
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private Slider thresholdSlider;
        [SerializeField] private TMP_Text thresholdText;
        [Tooltip("내용 갱신 간격(초). 매 프레임 문자열을 만들면 가비지가 많아서 간격을 둔다")]
        [SerializeField] private float refreshInterval = 0.15f;

        // 문자열을 + 로 이어 붙이면 매번 새 문자열이 생겨서 StringBuilder를 재사용한다.

        private readonly StringBuilder _sb = new StringBuilder();
        private ViewContext _ctx;
        private float _next;

        public void Bind(ViewContext context)
        {
            _ctx = context;
            context.Selection.Changed += OnSelectionChanged;
            if (thresholdSlider != null) thresholdSlider.onValueChanged.AddListener(OnThresholdChanged);
            OnSelectionChanged();
        }

        public void Unbind()
        {
            if (_ctx != null) _ctx.Selection.Changed -= OnSelectionChanged;
            if (thresholdSlider != null) thresholdSlider.onValueChanged.RemoveListener(OnThresholdChanged);
            _ctx = null;
        }

        // 선택이 바뀌면: 패널 열기/닫기, 제목, 분류기면 슬라이더 표시. 본문은 Update에서 주기적으로.
        private void OnSelectionChanged()
        {
            var selected = _ctx?.Selection.Selected;
            if (panel != null) panel.SetActive(selected != null);
            if (selected == null) return;

            if (titleText != null) titleText.text = selected.Spec.DisplayName;
            bool isSorter = selected is ConditionSorterFacility;
            if (thresholdSlider != null)
            {
                thresholdSlider.gameObject.SetActive(isSorter);
                // SetValueWithoutNotify: 값만 맞추고 onValueChanged는 안 부른다(무한 루프·의도치 않은 변경 방지).
                if (isSorter) thresholdSlider.SetValueWithoutNotify(((ConditionSorterFacility)selected).Threshold);
            }
            _next = 0f;
        }

        private void OnThresholdChanged(float value)
        {
            if (_ctx == null || !(_ctx.Selection.Selected is ConditionSorterFacility sorter)) return;
            if (_ctx.Session.Flow.CurrentId != GamePhaseId.Build) return; // 운영 중엔 못 바꿈
            sorter.Threshold = Mathf.Round(value);
            if (thresholdText != null) thresholdText.text = $"유통기한 < {sorter.Threshold:0}초";
        }

        private void Update()
        {
            if (_ctx?.Selection.Selected == null || bodyText == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + refreshInterval;
            bodyText.text = Describe(_ctx.Selection.Selected);
        }

        // 설비 종류별 본문. switch의 "case 타입 변수:" = 타입이 맞으면 그 타입으로 꺼내 쓰는 패턴 매칭.
        private string Describe(Facility facility)
        {
            _sb.Clear();
            float now = _ctx.Session.Simulation.Now;

            switch (facility)
            {
                case StorageFacility storage:
                    var c = storage.Container;
                    _sb.AppendLine($"{c.TypeKey}  {c.Count}/{c.Capacity}");
                    int i = 0;
                    foreach (var item in c.GetDisplayOrder())
                    {
                        if (item == null) continue;
                        _sb.AppendLine($"{++i,2}. {item.Label}  남은 {item.RemainingLife(now):0}초");
                    }
                    break;

                case OutboundFacility outbound:
                    _sb.AppendLine($"대기 주문 {outbound.Orders.Count}");
                    var v = outbound.LastViolation;
                    if (v != null)
                    {
                        _sb.AppendLine($"\n<b>마지막 순서 위반</b> ({UiText.Name(v.Kind)})");
                        _sb.AppendLine($"꺼낸 것: {v.Picked.Label}  /  정답: {v.Expected.Label}");
                        _sb.AppendLine(v.Reason);
                    }
                    break;

                case TransportFacility transport:
                    _sb.AppendLine($"올라간 물건 {transport.Transits.Count}");
                    break;
            }
            return _sb.ToString();
        }
    }
}
