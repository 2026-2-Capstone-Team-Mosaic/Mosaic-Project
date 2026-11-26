using System;
using UnityEngine;

namespace Mosaic.Presentation
{
    public sealed class GridTileButtonView : MonoBehaviour
    {
        [SerializeField] private string _tileId;
        [SerializeField] private UnityEngine.UI.Button _button;
        [SerializeField] private UnityEngine.UI.Image _background;
        [SerializeField] private GameObject _selectedBorder;
        [SerializeField] private TMPro.TextMeshProUGUI _label;
        [SerializeField] private GridTileIconGraphic _icon;
        [SerializeField] private Color _idleColor = new Color(0.07f, 0.1f, 0.14f, 1f);

        private GridTileSelectionModel _selection;
        private GridTileDefinition _definition;
        public string TileId => _tileId;
        public UnityEngine.UI.Button Button => _button;
        public bool IsSelected => _selection != null && _selection.SelectedTileId == _tileId;

        public void Bind(GridTileSelectionModel selection)
        {
            Unbind();
            if (_button == null || _background == null || _selectedBorder == null || _label == null || _icon == null)
                throw new InvalidOperationException("타일 선택 버튼의 참조가 누락되었습니다.");
            if (selection == null || !selection.TryGet(_tileId, out _definition))
                throw new InvalidOperationException("버튼에 해당하는 타일 정의가 없습니다: " + _tileId);
            _selection = selection;
            _label.text = _definition.DisplayName;
            _icon.SetShape(_definition.IconShape);
            _icon.color = _definition.DisplayColor;
            _button.onClick.AddListener(OnClicked);
            _selection.OnSelectionChanged += OnSelectionChanged;
            Refresh();
        }

        public void Unbind()
        {
            if (_button != null) _button.onClick.RemoveListener(OnClicked);
            if (_selection != null) _selection.OnSelectionChanged -= OnSelectionChanged;
            _selection = null;
        }

        private void OnClicked() => _selection.TrySelect(_tileId);
        private void OnSelectionChanged(GridTileDefinition definition) => Refresh();

        private void Refresh()
        {
            _selectedBorder.SetActive(IsSelected);
            _background.color = IsSelected ? Color.Lerp(_idleColor, _definition.DisplayColor, 0.22f) : _idleColor;
        }

        private void OnDisable() => Unbind();
    }
}
