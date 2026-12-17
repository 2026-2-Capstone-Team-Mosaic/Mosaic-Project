using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mosaic.Tests
{
    public class QueueInspectorTests
    {
        private QueueInspectorView _view;
        private QueueContainer _queue;

        [SetUp]
        public void Create()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/QueueInspector.prefab");
            Assert.IsNotNull(prefab);
            _view = Object.Instantiate(prefab).GetComponent<QueueInspectorView>();
            Assert.IsNotNull(_view);
            _queue = new QueueContainer(30);
        }

        [TearDown]
        public void Dispose()
        {
            if (_view != null) Object.DestroyImmediate(_view.gameObject);
        }

        private Image Slot(int n) => _view.transform.Find($"Slot {n}").GetComponent<Image>();
        private Vector2 Position(int n) => Slot(n).rectTransform.anchoredPosition;

        private Item Add(int id, ItemType type = ItemType.A)
        {
            var item = TestItems.MakeItem(id, 0, 100, type);
            _queue.TryInsert(item);
            return item;
        }

        [TestCase(Direction.Up, -1, 1)]
        [TestCase(Direction.Right, 1, 1)]
        [TestCase(Direction.Down, 1, -1)]
        [TestCase(Direction.Left, -1, -1)]
        public void Rotation_PreservesFifoAndDrawsNearSideLast(Direction facing, int x, int y)
        {
            var first = Add(1, ItemType.B);
            Add(2);
            _view.Render(_queue, Direction.Down);
            _view.Render(_queue, facing);
            var step = Position(1) - Position(2);
            Assert.Greater(step.x * x, 0);
            Assert.Greater(step.y * y, 0);
            Assert.AreEqual(92f, step.magnitude, 0.01f);
            Assert.AreEqual(y < 0, Slot(1).transform.GetSiblingIndex() > Slot(2).transform.GetSiblingIndex());
            InspectorBoxAssert.Is(Slot(1), ItemType.B, true);
            InspectorBoxAssert.Is(Slot(2), ItemType.A, false);
            Assert.AreSame(first, _queue.GetDisplayOrder()[0]);
            Assert.AreEqual(2, _queue.Count);
        }

        [Test]
        public void SeventhArrival_AbbreviatesMiddle_AndPickupRevealsAllSix()
        {
            for (int i = 1; i <= 6; i++) Add(i, i == 6 ? ItemType.B : ItemType.A);
            _view.Render(_queue);
            var gap = _view.transform.Find("Gap").gameObject;
            Assert.IsFalse(gap.activeSelf);
            var last = Add(7);
            _view.Store(_queue, last, 1f);
            _view.Tick(_queue, 1.6f);
            Assert.IsTrue(gap.activeSelf);
            Assert.IsFalse(Slot(4).gameObject.activeSelf);
            InspectorBoxAssert.Is(Slot(5), ItemType.B, false);
            InspectorBoxAssert.Is(Slot(6), ItemType.A, false);
            Assert.IsNull(_view.transform.Find("Outgoing"));

            _queue.Take(_queue.GetDisplayOrder()[0]);
            _view.Tick(_queue, 2f);
            Assert.IsFalse(gap.activeSelf);
            for (int i = 1; i <= 6; i++) Assert.IsTrue(Slot(i).gameObject.activeSelf);
            Assert.AreEqual(6, _queue.Count);
        }

        [Test]
        public void ArrivalAndPickup_UseOppositeEndsAndSimulationTime()
        {
            var first = Add(1);
            Add(2, ItemType.B);
            _view.Render(_queue, Direction.Left);
            var head = Position(1);
            var second = Position(2);
            var third = Add(3, ItemType.B);
            _view.Store(_queue, third, 1f);
            var entry = Position(3);
            _view.Tick(_queue, 1.6f);
            Assert.Greater(entry.x, Position(3).x);
            Assert.Greater(Position(3).x, second.x);

            _queue.Take(first);
            _view.Tick(_queue, 2f);
            Assert.AreEqual(second, Position(1));
            InspectorBoxAssert.Is(Slot(1), ItemType.B, true);
            var exit = _view.transform.Find("Outgoing").GetComponent<Image>();
            _view.Tick(_queue, 2.2f);
            Assert.Less(exit.rectTransform.anchoredPosition.x, head.x);
            var moving = Position(1);
            Assert.That(moving.x, Is.InRange(head.x, second.x));
            _view.Tick(_queue, 2.2f);
            Assert.AreEqual(moving, Position(1));
            _view.Tick(_queue, 2.6f);
            Assert.That(Vector2.Distance(head, Position(1)), Is.LessThan(0.001f));
            Assert.IsFalse(exit.gameObject.activeSelf);
        }

        [Test]
        public void DiscardDoesNotAnimatePickup_AndSwitchingClearsOutgoingAndSlots()
        {
            var first = Add(1);
            var second = Add(2);
            _view.Render(_queue);
            _view.Discard(second);
            _queue.Take(second);
            _view.Tick(_queue, 1f);
            Assert.IsNull(_view.transform.Find("Outgoing"));
            _queue.Take(first);
            _view.Tick(_queue, 2f);
            _view.Render(new QueueContainer(30), Direction.Up);
            Assert.IsFalse(_view.transform.Find("Outgoing").gameObject.activeSelf);
            for (int i = 1; i <= 6; i++) Assert.IsFalse(Slot(i).gameObject.activeSelf);
        }
    }
}
