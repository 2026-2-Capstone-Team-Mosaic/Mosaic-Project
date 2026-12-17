using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 하단 설치 도구. 해금된 설비만 버튼으로 만든다(Day가 바뀔 때마다 다시 만듦).
    /// 버튼 목록을 코드에 하드코딩하지 않고 데이터(해금 목록)에서 만드는 이유: 설비가 늘어도 UI 코드는 그대로.
    /// </summary>
    /// <remarks>
    /// 버튼을 누르면 SelectionModel.SetBuildTool만 부른다. 실제 설치는 BuildInputController가 한다(서로 모름).
    /// 정비 단계가 아니면 버튼을 비활성화하고 들고 있던 도구도 내려놓는다.
    /// </remarks>
    public sealed class BuildToolbarView : MonoBehaviour, ISessionView
    {
        [Tooltip("버튼을 넣을 부모(Horizontal Layout Group 권장)")]
        [SerializeField] private Transform buttonRoot;
        [SerializeField] private Button buttonPrefab;
        [SerializeField] private UiTheme theme;
        [SerializeField] private Sprite cargoA;
        [SerializeField] private Sprite cargoB;
        [Tooltip("지금 고른 도구 버튼 색 (버튼에 ThemedButton이 없을 때만 씀)")]
        [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.4f);

        private readonly Dictionary<FacilityDefinition, Button> _buttons = new Dictionary<FacilityDefinition, Button>();
        private ViewContext _ctx;
        private Button _itemButton;
        private ItemNumberPanel _itemPanel;
        private Button _expand;
        private ExpansionOverlay _overlay;
        private readonly Dictionary<ConveyorTileView, RenderTexture> _thumbnails = new();

        public void Bind(ViewContext context)
        {
            _ctx = context;
            ItemNumberPanel.Load(context.Session.Context.Items);
            context.Events.PhaseChanged += OnPhaseChanged;
            context.Selection.Changed += RefreshHighlight;
        }

        public void Unbind()
        {
            if (_ctx != null)
            {
                _ctx.Events.PhaseChanged -= OnPhaseChanged;
                _ctx.Selection.Changed -= RefreshHighlight;
            }
            if (_itemPanel) Destroy(_itemPanel.gameObject);
            if (_itemButton) Destroy(_itemButton.gameObject);
            if (_expand) Destroy(_expand.gameObject);
            if (_overlay) Destroy(_overlay.gameObject);
            _ctx = null;
        }

        private void OnDestroy()
        {
            foreach (var thumbnail in _thumbnails.Values)
            {
                thumbnail.Release();
                Destroy(thumbnail);
            }
        }

        private void OnPhaseChanged(GamePhaseId from, GamePhaseId to)
        {
            if (_itemPanel) _itemPanel.gameObject.SetActive(false);
            if (to == GamePhaseId.Build) Rebuild();
            SetInteractable(to == GamePhaseId.Build);
        }

        private void OpenItemNumbers()
        {
            if (_ctx.Session.Flow.CurrentId != GamePhaseId.Build) return;
            _ctx.Selection.Clear();
            if (!_itemPanel)
            {
                var canvas = buttonRoot.GetComponentInParent<Canvas>().rootCanvas;
                var root = new GameObject("ItemNumbers", typeof(RectTransform)) { layer = canvas.gameObject.layer };
                root.SetActive(false);
                root.transform.SetParent(canvas.transform, false);
                _itemPanel = root.AddComponent<ItemNumberPanel>();
                _itemPanel.Initialize(_ctx, theme, buttonPrefab.GetComponentInChildren<TMP_Text>().font, cargoA, cargoB);
            }
            _itemPanel.transform.SetAsLastSibling();
            _itemPanel.gameObject.SetActive(true);
        }

        // 버튼 전부 지우고 해금 목록으로 다시 만들기. Day마다 1번이라 비용은 신경 안 써도 됨.
        private void Rebuild()
        {
            // Destroy는 프레임 끝에 지워서, 그 전에 꺼 둬야 레이아웃(툴바 폭)에서 바로 빠진다.
            foreach (var b in _buttons.Values)
                if (b != null) { b.gameObject.SetActive(false); Destroy(b.gameObject); }
            _buttons.Clear();
            if (_expand) { _expand.gameObject.SetActive(false); Destroy(_expand.gameObject); }

            if (!_itemButton)
            {
                _itemButton = Instantiate(buttonPrefab, buttonRoot);
                _itemButton.name = "ItemNumberSettings";
                _itemButton.transform.SetAsFirstSibling();
                _itemButton.gameObject.AddComponent<BuildToolButton>().Configure("물품 번호 설정", cargoB, 80f);
                _itemButton.onClick.AddListener(OpenItemNumbers);
            }

            bool playground = _ctx.Session.IsPlayground;
            var unlocked = _ctx.Session.Placement.Unlocked;
            var defs = _ctx.Database.Facilities
                .Where(d => d != null && d.ShowInToolbar(playground) && unlocked.Contains(d.Spec.Id))
                .OrderBy(d => d.SortOrder);

            foreach (var def in defs)
            {
                var button = Instantiate(buttonPrefab, buttonRoot);
                button.gameObject.AddComponent<BuildToolButton>().Configure(def, playground);
                if (def.ConveyorVisual != null && def.Icon == null) StartCoroutine(ShowConveyorModel(def, button));

                // 람다가 반복 변수(def)를 직접 붙잡으면 C# 버전에 따라 마지막 값만 잡히는 문제가 있어 복사해 둔다.
                // 같은 버튼을 다시 누르면 도구 해제(토글).
                var captured = def;
                button.onClick.AddListener(() =>
                    _ctx.Selection.SetBuildTool(_ctx.Selection.BuildTool == captured ? null : captured));
                _buttons[def] = button;
            }
            if (_ctx.Session.IsPlayground && _ctx.Session.Expansion.RegionCount.X > 0)
            {
                if (!_overlay)
                {
                    var canvas = buttonRoot.GetComponentInParent<Canvas>().rootCanvas;
                    var overlay = new GameObject("Expansion Regions", typeof(RectTransform), typeof(CanvasRenderer));
                    overlay.SetActive(false);
                    overlay.transform.SetParent(canvas.transform, false);
                    _overlay = overlay.AddComponent<ExpansionOverlay>();
                    _overlay.Bind(_ctx, buttonPrefab.GetComponentInChildren<TMP_Text>().font);
                }
                _expand = Instantiate(buttonPrefab, buttonRoot);
                _expand.name = "ExpandWarehouse";
                _expand.GetComponentInChildren<TMP_Text>().text = "\uCC3D\uACE0 \uD655\uC7A5";
                _expand.onClick.AddListener(_ctx.Selection.ToggleExpansion);
            }
            RefreshHighlight();
        }

        private IEnumerator ShowConveyorModel(FacilityDefinition definition, Button button)
        {
            // Wait for URP to render before generating the conveyor thumbnail.
            yield return null;
            if (_ctx == null || button == null || !_buttons.TryGetValue(definition, out var current)
                || current != button)
                yield break;

            if (!_thumbnails.TryGetValue(definition.ConveyorVisual, out var thumbnail))
            {
                thumbnail = ConveyorThumbnail.Render(definition);
                if (thumbnail != null) _thumbnails.Add(definition.ConveyorVisual, thumbnail);
            }
            if (thumbnail == null) yield break;
            ConveyorThumbnail.Attach(button.transform, thumbnail);
            button.GetComponent<BuildToolButton>().UseThumbnail();
        }

        private void SetInteractable(bool on)
        {
            if (_itemButton)
            {
                _itemButton.interactable = on;
                _itemButton.GetComponent<CanvasGroup>().alpha = on ? 1f : 0.45f;
            }
            foreach (var b in _buttons.Values)
            {
                b.interactable = on;
                b.GetComponent<CanvasGroup>().alpha = on ? 1f : 0.45f;
            }
            if (!on) _ctx?.Selection.SetBuildTool(null);
        }

        // SelectionModel.Changed마다: 고른 도구 버튼만 강조색.
        private void RefreshHighlight()
        {
            if (_ctx == null) return;
            if (_expand)
            {
                _overlay.gameObject.SetActive(_ctx.Selection.Expanding);
                _expand.interactable = _ctx.Session.Expansion.Available().Any();
                _expand.GetComponent<ThemedButton>()?.SetSelected(_ctx.Selection.Expanding);
                _expand.GetComponentInChildren<TMP_Text>().text = _ctx.Selection.Expanding
                    ? "\uD655\uC7A5 \uC885\uB8CC" : "\uCC3D\uACE0 \uD655\uC7A5";
            }
            foreach (var pair in _buttons)
            {
                bool selected = pair.Key == _ctx.Selection.BuildTool;
                var themed = pair.Value.GetComponent<ThemedButton>();
                if (themed != null) { themed.SetSelected(selected); continue; }
                var image = pair.Value.targetGraphic;
                if (image != null) image.color = selected ? selectedColor : Color.white;
            }
        }
    }
}
