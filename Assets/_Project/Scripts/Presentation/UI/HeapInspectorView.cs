using Mosaic.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Action = Mosaic.Presentation.HeapPlayback.Action;

namespace Mosaic.Presentation
{
    public sealed class HeapInspectorView : StorageInspectorPanel
    {
        protected override string PanelTitle => "힙 창고";
        protected override string FirstLabel => "다음 출고 물품";
        protected override string FirstTag => "ROOT";
        protected override string SecondLabel => "남은 유통기한";
        protected override string ThirdLabel => "10초 이내 만료";
        protected override int SlotCount => HeapPlayback.Visible;
        protected override string OverflowText(int count) => $"아래에 {count - SlotCount}개 더 있음";
        protected override Vector2 MarkerPosition(int visible) => new(246, -85);

        [SerializeField] private Sprite cargo;
        private readonly HeapPlayback _motion = new();
        private readonly Image[] _boxes = new Image[HeapPlayback.Visible];
        private readonly TMP_Text[] _labels = new TMP_Text[HeapPlayback.Visible];
        private HeapRackGraphic _rack;
        private Item _discard;
        private float _lastTime;

        public override void Render(IItemContainer container, Direction facing = Direction.Right, float now = 0f)
            => Display(container, now, null, true);

        public override void Store(IItemContainer container, Item item, float now)
            => Display(container, now, item, false);

        public override void Discard(Item item)
        {
            if (Stock.Count > 0 && Stock[0] == item) _discard = item;
        }

        public override void Tick(IItemContainer container, float now) => Display(container, now, null, now < _lastTime);

        private void BuildRack()
        {
            _rack = Rect(transform, "Rack", 0, 0, 380, 350).gameObject.AddComponent<HeapRackGraphic>();
            _rack.raycastTarget = false;
            for (int i = 0; i < SlotCount; i++)
            {
                var slot = Rect(transform, $"Node {i}", 0, 0, 94, 86);
                slot.pivot = new Vector2(.5f, .5f);
                _boxes[i] = slot.gameObject.AddComponent<Image>();
                _boxes[i].raycastTarget = false;
                _labels[i] = Label(slot, "Deadline", "", 15, 74, 64, theme.ink, 15);
                _labels[i].alignment = TextAlignmentOptions.Center;
            }
        }

        protected override void UpdateSummary(Item top, TMP_Text second, TMP_Text third, float now)
        {
            int urgent = 0;
            bool hasDeadline = false;
            foreach (var item in Stock)
            {
                if (!Expires(item)) continue;
                hasDeadline = true;
                if (item.RemainingLife(now) <= 10f) urgent++;
            }
            second.text = top == null ? "-" : Life(top);
            second.color = urgent > 0 ? theme.urgent : theme.ink;
            third.text = hasDeadline ? $"{urgent}개" : "없음";
        }

        private void Display(IItemContainer container, float now, Item incoming, bool instant)
        {
            if (_rack == null) BuildRack();
            _lastTime = now;
            _motion.Sync((HeapContainer)container, now, instant, incoming, _discard);
            _discard = null;
            SyncPanel(container, _motion.Ordered, now, instant);
            var action = _motion.Current;
            Operation.text = action switch
            {
                Action.Arrival => "입고",
                Action.Exit => "출고",
                Action.Replace => "루트 교체",
                Action.Up => "SIFT UP",
                Action.Down => "SIFT DOWN",
                _ => "최소 힙"
            };
            Operation.color = action == Action.Arrival || action == Action.Up ? theme.good : theme.hazard;
            bool swap = action == Action.Up || action == Action.Down;
            _rack.Highlight(swap ? Mathf.Max(_motion.From, _motion.To) : -1);
            float t = Mathf.SmoothStep(0, 1, _motion.Progress);
            for (int i = 0; i < SlotCount; i++)
            {
                var box = _boxes[i];
                bool occupied = i < _motion.Frame.Count;
                if (box.gameObject.activeSelf != occupied) box.gameObject.SetActive(occupied);
                if (!occupied) continue;
                var item = _motion.Frame[i];
                var point = HeapRackGraphic.Dock(i);
                float alpha = 1;
                if (swap && (i == _motion.From || i == _motion.To))
                {
                    int other = i == _motion.From ? _motion.To : _motion.From;
                    var end = HeapRackGraphic.Dock(other);
                    point = Vector2.Lerp(point, end, t) + Vector2.Perpendicular(end - point).normalized
                        * (26 * Mathf.Sin(Mathf.PI * t));
                }
                else if (action == Action.Arrival && i == _motion.To)
                {
                    point += new Vector2(point.x < 190 ? -65 : 65, 34) * (1 - t);
                    alpha = t;
                }
                else if (action == Action.Exit && i == 0)
                {
                    point += Vector2.up * (t * 60);
                    alpha = 1 - t;
                }
                else if (action == Action.Replace && i == 0)
                {
                    var from = _motion.From < SlotCount ? HeapRackGraphic.Dock(_motion.From) : new Vector2(190, -327);
                    point = Vector2.Lerp(from, point, t) + Vector2.right * (55 * Mathf.Sin(Mathf.PI * t));
                }
                box.rectTransform.anchoredPosition = point + Vector2.up * 13;
                box.sprite = cargo;
                var color = theme.ItemColor(item.Type);
                color.a = alpha;
                box.color = color;
                var label = _labels[i];
                if (Expires(item))
                    label.SetText("{0}초", Mathf.Max(0, Mathf.CeilToInt(item.RemainingLife(now))));
                else label.text = item.Label;
                var tint = i == 0 ? theme.hazard : theme.muted;
                tint.a = alpha;
                label.color = tint;
            }
        }
    }
}
