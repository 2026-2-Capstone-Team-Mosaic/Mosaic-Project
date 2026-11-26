using System;
using UnityEngine;

namespace Mosaic.Presentation
{
    public sealed class GridTileToolbarView : MonoBehaviour
    {
        [SerializeField] private GridTileButtonView[] _buttons;
        public RectTransform Panel => (RectTransform)transform;
        public int ButtonCount => _buttons == null ? 0 : _buttons.Length;

        public void Bind(GridTileSelectionModel selection)
        {
            if (selection == null || _buttons == null || _buttons.Length != selection.Definitions.Count)
                throw new InvalidOperationException("타일 정의 수와 선택 버튼 수가 다릅니다.");
            for (int index = 0; index < _buttons.Length; index++)
            {
                if (_buttons[index] == null) throw new InvalidOperationException("타일 선택 버튼이 누락되었습니다.");
                for (int previous = 0; previous < index; previous++)
                    if (_buttons[previous].TileId == _buttons[index].TileId)
                        throw new InvalidOperationException("선택 버튼의 타일 ID가 중복되었습니다.");
                _buttons[index].Bind(selection);
            }
        }

        public void Unbind()
        {
            if (_buttons == null) return;
            for (int index = 0; index < _buttons.Length; index++)
                if (_buttons[index] != null) _buttons[index].Unbind();
        }

        public GridTileButtonView FindButton(string tileId)
        {
            if (_buttons == null) return null;
            for (int index = 0; index < _buttons.Length; index++)
                if (_buttons[index] != null && _buttons[index].TileId == tileId) return _buttons[index];
            return null;
        }

        private void OnDisable() => Unbind();
    }
}
