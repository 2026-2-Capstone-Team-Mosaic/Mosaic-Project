using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Tests
{
    /// <summary>
    /// 인스펙터 상자는 무채색 그림(Cargo / CargoTop)에 물건 색을 곱해 그린다.
    /// 그림 이름(맨 앞인지)과 색(무슨 물건인지)을 같이 확인한다.
    /// </summary>
    public static class InspectorBoxAssert
    {
        private static UiTheme _theme;
        private static UiTheme Theme => _theme != null ? _theme
            : _theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/_Project/Data/UiTheme.asset");

        public static bool Matches(Image image, ItemType type, bool top)
        {
            var expected = Theme.ItemColor(type);
            var c = image.color;
            return image.sprite != null && image.sprite.name == (top ? "CargoTop" : "Cargo")
                && Mathf.Approximately(c.r, expected.r) && Mathf.Approximately(c.g, expected.g)
                && Mathf.Approximately(c.b, expected.b);
        }

        public static void Is(Image image, ItemType type, bool top)
        {
            Assert.AreEqual(top ? "CargoTop" : "Cargo", image.sprite.name);
            var expected = Theme.ItemColor(type);
            Assert.AreEqual(expected.r, image.color.r, 1e-3f, $"{type} 색");
            Assert.AreEqual(expected.g, image.color.g, 1e-3f, $"{type} 색");
            Assert.AreEqual(expected.b, image.color.b, 1e-3f, $"{type} 색");
        }
    }
}
