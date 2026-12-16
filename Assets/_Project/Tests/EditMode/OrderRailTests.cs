using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Mosaic.Tests
{
    public class OrderRailTests
    {
        private InspectorView _inspector;
        private GameObject _general;
        private OrderRailView _rail;
        private TMP_Text _text;
        private SelectionModel _selection;
        private GameSession _session;

        [SetUp]
        public void SetUp()
        {
            _session = TestWorld.CreateSession();
            _session.StartNewGame();
            _selection = new SelectionModel();
            _inspector = new GameObject("Inspector").AddComponent<InspectorView>();
            _general = new GameObject("Panel");
            _general.transform.SetParent(_inspector.transform);
            _rail = new GameObject("OrderRail", typeof(RectTransform)).AddComponent<OrderRailView>();
            _rail.transform.SetParent(_inspector.transform);
            ((RectTransform)_rail.transform).sizeDelta = new Vector2(380, 128);
            _text = new GameObject("RailText", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _text.transform.SetParent(_rail.transform);
            _text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSansKR-Regular SDF.asset");
            _text.rectTransform.anchorMin = Vector2.zero;
            _text.rectTransform.anchorMax = Vector2.one;
            _text.rectTransform.sizeDelta = new Vector2(-40, -32);
            var rail = new SerializedObject(_rail);
            rail.FindProperty("text").objectReferenceValue = _text;
            rail.ApplyModifiedPropertiesWithoutUndo();
            var inspector = new SerializedObject(_inspector);
            inspector.FindProperty("orderRail").objectReferenceValue = _rail;
            inspector.FindProperty("panel").objectReferenceValue = _general;
            inspector.ApplyModifiedPropertiesWithoutUndo();
            _inspector.Bind(new ViewContext(_session, null, null, null, _selection));
        }

        [TearDown]
        public void TearDown()
        {
            _inspector.Unbind();
            Object.DestroyImmediate(_inspector.gameObject);
        }

        [Test]
        public void SwitchPorts_UpdatesImmediately_WithoutMixingOrders()
        {
            var a = (OutboundFacility)_session.Grid.Get(new GridPos(4, 1));
            var b = (OutboundFacility)_session.Placement.PlaceFixed(a.Spec, new GridPos(6, 1), Direction.Right, "B");
            a.EnqueueOrder(new Order(1, "A", ItemType.A, OrderKind.Fifo, ItemShape.None, 3, 0, 15));
            Assert.IsFalse(_rail.gameObject.activeSelf);

            _selection.Select(a);
            Assert.IsTrue(_rail.gameObject.activeSelf);
            Assert.IsFalse(_general.activeSelf);
            StringAssert.Contains("출고구 A", _text.text);
            StringAssert.Contains("×3", _text.text);
            StringAssert.Contains("15초", _text.text);

            _selection.Select(b);
            StringAssert.Contains("출고구 B", _text.text);
            StringAssert.Contains("대기 주문 0/4", _text.text);
            StringAssert.DoesNotContain("×3", _text.text);
            _selection.Clear();
            Assert.IsFalse(_rail.gameObject.activeSelf);
        }

        [Test]
        public void SwitchingToAnotherFacility_OrResettingTheMap_ClosesOrders()
        {
            var a = _session.Grid.Get(new GridPos(4, 1));
            _selection.Select(a);
            _selection.Select(_session.Grid.Get(new GridPos(0, 1)));
            Assert.IsTrue(_general.activeSelf);
            Assert.IsFalse(_rail.gameObject.activeSelf);
            _selection.Select(a);
            _session.StartNewGame();
            Assert.IsNull(_selection.Selected);
            Assert.IsFalse(_rail.gameObject.activeSelf);
        }
    }
}
