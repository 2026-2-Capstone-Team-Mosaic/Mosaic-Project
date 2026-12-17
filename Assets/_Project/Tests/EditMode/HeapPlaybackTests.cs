using System.Linq;
using Mosaic.Core;
using Mosaic.Presentation;
using NUnit.Framework;
using Motion = Mosaic.Presentation.HeapPlayback.Action;

namespace Mosaic.Tests
{
    public class HeapPlaybackTests
    {
        private static HeapContainer Example()
        {
            var heap = new HeapContainer(30);
            foreach (int life in new[] { 8, 17, 12, 32, 21, 26 })
                heap.TryInsert(TestItems.MakeItem(life, 0, life));
            return heap;
        }

        [Test]
        public void InsertionAndRemovalReplayThePathWhileInventoryTracksLiveStock()
        {
            var heap = Example();
            var playback = new HeapPlayback();
            playback.Sync(heap, 0, true);
            var incoming = TestItems.MakeItem(4, 0, 4, ItemType.B);
            heap.TryInsert(incoming);
            playback.Sync(heap, 0, incoming: incoming);
            Assert.AreEqual(Motion.Arrival, playback.Current);
            Assert.AreEqual(6, playback.To);
            Assert.AreSame(incoming, playback.Ordered[0]);
            playback.Sync(heap, .6f);
            Assert.AreEqual(Motion.Up, playback.Current);
            Assert.AreEqual(2, playback.To);
            float progress = playback.Progress;
            playback.Sync(heap, .6f);
            Assert.AreEqual(progress, playback.Progress);
            playback.Sync(heap, 1.1f);
            Assert.AreEqual(0, playback.To);
            playback.Sync(heap, 1.5f);
            CollectionAssert.AreEqual(heap.Items, playback.Frame);
            Assert.AreSame(incoming, playback.Frame[0]);

            heap.Take(incoming);
            playback.Sync(heap, 2);
            Assert.AreEqual(Motion.Exit, playback.Current);
            Assert.AreSame(incoming, playback.Frame[0]);
            Assert.AreEqual(8, playback.Ordered[0].Id);
            playback.Sync(heap, 2.6f);
            Assert.AreEqual(Motion.Replace, playback.Current);
            Assert.AreEqual(12, playback.Frame[0].Id);
            playback.Sync(heap, 3.1f);
            Assert.AreEqual(Motion.Down, playback.Current);
            Assert.AreEqual(2, playback.To);
            playback.Sync(heap, 3.6f);
            Assert.AreEqual(Motion.Idle, playback.Current);
            CollectionAssert.AreEqual(heap.Items, playback.Frame);
            CollectionAssert.AreEqual(new[] { 8, 12, 17, 21, 26, 32 }, playback.Ordered.Select(item => item.Id));
        }

        [Test]
        public void LargeHeapHiddenItemsAndDiscardsDoNotCorruptRealStock()
        {
            var heap = new HeapContainer(30);
            var playback = new HeapPlayback();
            for (int id = 30; id > 0; id--)
            {
                var item = TestItems.MakeItem(id, 0, 30);
                heap.TryInsert(item);
                playback.Sync(heap, 30 - id, incoming: item);
                Assert.Less(playback.To, HeapPlayback.Visible);
                Assert.AreEqual(id, playback.Ordered[0].Id);
            }
            var before = heap.Items.ToArray();
            playback.Sync(heap, 40);
            CollectionAssert.AreEqual(before, heap.Items);
            CollectionAssert.AreEqual(before, playback.Frame);
            var root = before[0];
            heap.Take(root);
            playback.Sync(heap, 41, discarded: root);
            Assert.AreEqual(Motion.Idle, playback.Current);
            heap.Take(heap.GetDisplayOrder()[0]);
            playback.Sync(heap, 42);
            playback.Sync(heap, 43.2f);
            Assert.Less(playback.To, HeapPlayback.Visible);
            playback.Sync(new HeapContainer(30), 0, true);
            Assert.IsEmpty(playback.Frame);
            Assert.IsEmpty(playback.Ordered);
        }

        [TestCase("stack")]
        [TestCase("queue")]
        [TestCase("heap")]
        [TestCase("basic")]
        public void PreviewUsesIsolatedStockAndFreezesAtZeroDelta(string kind)
        {
            IItemContainer live = kind switch
            {
                "stack" => new StackContainer(30),
                "queue" => new QueueContainer(30),
                "heap" => new HeapContainer(30),
                _ => BasicContainer.CreatePlayground()
            };
            var preview = new InspectorPreview(live);
            if (preview.Container is BasicContainer array)
                array.SetProgram(ArraySortProgram.Preset(ArraySortProgram.Algorithm.Bubble));
            Assert.IsNotNull(preview.Advance(ArrayPlayback.ArrivalSeconds * 3));
            float time = preview.Now;
            preview.Advance(0);
            Assert.AreEqual(time, preview.Now);
            for (int i = 0; i < 1000; i++) preview.Advance(.05f);
            Assert.AreEqual(0, live.Count);
            Assert.LessOrEqual(preview.Container.Count, preview.Container.Capacity);
        }
    }
}
