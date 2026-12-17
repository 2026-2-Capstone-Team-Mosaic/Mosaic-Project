using System.Linq;
using Algorithm = Mosaic.Core.ArraySortProgram.Algorithm;
using Motion = Mosaic.Core.ArraySortProgram.Motion;
using Mosaic.Core;
using NUnit.Framework;

namespace Mosaic.Tests
{
    public class ArraySortTests
    {
        [TestCase("A000101020203030404050001010202030304", Algorithm.Bubble)]
        [TestCase("D010002010302040305040100020103020403", Algorithm.Bubble)]
        [TestCase("A007f017e027c", Algorithm.Selection)]
        [TestCase("Dbf00be01", Algorithm.Selection)]
        [TestCase("A000101020001020303040405", Algorithm.Insertion)]
        [TestCase("A0001", Algorithm.Crafted)]
        [TestCase("A00010102020303040405", Algorithm.Crafted)]
        public void RecipeNameDoesNotReplaceRecordedSteps(string recipe, Algorithm expected)
        {
            Assert.IsTrue(ArraySortProgram.TryParse(recipe, out var program));
            Assert.AreEqual(expected, program.DisplayMethod);
            Assert.AreEqual(Algorithm.Crafted, program.Method);
        }

        [TestCase("A000301040204", false)]
        [TestCase("D05000100", true)]
        public void RecordedComparisonsRunBeforeCleanupAndStayLocal(string recipe, bool descending)
        {
            Assert.IsTrue(ArraySortProgram.TryParse(recipe, out var program));
            Assert.AreEqual(descending, program.Descending);
            int[] sample = { 38, 27, 43, 3, 9, 82 };
            var steps = program.Run(sample).ToList();
            Assert.AreEqual(recipe[2] - '0', steps[0].Left);
            Assert.AreEqual(recipe[4] - '0', steps[0].Right);
            Assert.IsTrue(steps[0].Swap);
            CollectionAssert.AreEqual(descending ? new[] {82,43,38,27,9,3} : new[] {3,9,27,38,43,82}, sample);

            var array = new BasicContainer(30);
            var other = new BasicContainer(30);
            var stock = Enumerable.Range(0, 30).Select(i =>
                TestItems.MakeItem(i + 1, i, 100, i % 2 == 0 ? ItemType.B : ItemType.A)).ToArray();
            foreach (var item in stock)
            {
                Assert.IsTrue(array.TryInsert(item));
                other.TryInsert(item);
            }
            array.Take(stock[2]);
            array.Take(stock[15]);
            array.SetProgram(program);
            Assert.IsNull(array.GetDisplayOrder()[2]);
            Assert.IsNull(array.GetDisplayOrder()[15]);
            Assert.IsTrue(array.TryInsert(stock[2]));
            Assert.IsNull(array.GetDisplayOrder()[15]);
            Assert.IsTrue(array.TryInsert(stock[15]));
            Assert.IsFalse(array.TryInsert(stock[0]));
            CollectionAssert.AreEquivalent(stock, array.Items);
            CollectionAssert.AreEqual(stock.Select(item => item.Number).OrderBy(n => descending ? -n : n),
                array.Items.Select(item => item.Number));
            Assert.IsNull(other.Program);
            CollectionAssert.AreEqual(stock, other.GetDisplayOrder());
            array.SetProgram(null);
            var first = array.GetDisplayOrder()[0];
            array.Take(first);
            array.Take(stock[15]);
            Assert.IsTrue(array.TryInsert(stock[15]));
            Assert.AreSame(stock[15], array.GetDisplayOrder()[0]);
        }

        [Test]
        public void MinMaxAreResolvedAgainstNewInputAndRespectLocks()
        {
            // 공방에서 맨 왼쪽과 전체 최솟값 비교 후 첫 칸을 잠그고 두 번째 칸과 남은 최솟값 비교.
            Assert.IsTrue(ArraySortProgram.TryParse("A007f017e", out var program));
            var values = new[] { 3, 8, 2, 9, 4, 1 };
            var steps = program.Run(values).ToList();
            Assert.AreEqual(5, steps[0].Right);
            Assert.AreEqual(2, steps[1].Right);
            Assert.IsTrue(ArraySortProgram.TryParse("D00bf", out var largest));
            Assert.AreEqual(5, largest.Run(values).First().Right);
        }

        [TestCase(null), TestCase(""), TestCase("A"), TestCase("D0"), TestCase("A00"),
         TestCase("X0001"), TestCase("A0006"), TestCase("A00ff"), TestCase("A0040"), TestCase("A00-1"), TestCase("A0000")]
        public void InvalidRecipesCannotBeInstalled(string input)
        {
            Assert.IsFalse(ArraySortProgram.TryParse(input, out _));
        }

        [Test]
        public void EveryStepMatchesItemPermutation([Values(Algorithm.Bubble, Algorithm.Selection,
            Algorithm.Insertion, Algorithm.Merge, Algorithm.Quick)] Algorithm method, [Values] bool descending)
        {
            var program = ArraySortProgram.Preset(method, descending);
            for (int mask = 0; mask < 64; mask++)
            {
                var keys = Enumerable.Range(0, 6).Select(i => mask >> i & 1).ToArray();
                var original = (int[])keys.Clone();
                var identities = Enumerable.Range(0, 6).ToArray();
                foreach (var step in program.Run(keys))
                {
                    step.Apply(identities);
                    CollectionAssert.AreEqual(keys, identities.Select(i => original[i]));
                }
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 6), identities);
                CollectionAssert.AreEqual(original.OrderBy(n => descending ? -n : n), keys);
            }
            var different = new[] { 4, 2, 5, 1, 3, 0 };
            var moves = program.Run(different).ToList();
            CollectionAssert.AreEqual(Enumerable.Range(0, 6).OrderBy(n => descending ? -n : n), different);
            var expected = method switch
            {
                Algorithm.Selection => Motion.Minimum,
                Algorithm.Insertion => Motion.Insert,
                Algorithm.Quick => Motion.Pivot,
                Algorithm.Merge => Motion.Merge,
                _ => Motion.Exchange
            };
            Assert.IsTrue(moves.Any(step => step.Kind == expected));
        }

        [Test]
        public void LastArrivalPrecedesFirstMoveAndResetCancelsWork()
        {
            var array = new BasicContainer(6, animate:true);
            array.SetProgram(ArraySortProgram.Preset(Algorithm.Bubble));
            var items = Enumerable.Range(0,6).Select(i => TestItems.MakeItem(i+1, 0, 100,
                i % 2 == 0 ? ItemType.B : ItemType.A)).ToArray();
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(array.TryInsert(items[i]));
                array.Playback.Advance(10);
                CollectionAssert.AreEqual(items.Take(i+1),array.Items);
                Assert.IsFalse(array.Playback.Complete);
                Assert.IsNull(array.Playback.Current);
            }
            Assert.IsTrue(array.TryInsert(items[5]));
            array.Playback.Advance(ArrayPlayback.ArrivalSeconds - .01f);
            Assert.IsNull(array.Playback.Current);
            Assert.IsFalse(array.TryInsert(items[0]));
            array.Playback.Advance(.02f);
            Assert.AreEqual(Motion.Compare, array.Playback.Current.Value.Kind);
            array.Playback.Advance(.26f);
            Assert.AreEqual(Motion.Exchange, array.Playback.Current.Value.Kind);
            CollectionAssert.AreEqual(items, array.Items);
            array.Playback.Advance(.44f);
            Assert.AreSame(items[1], array.GetDisplayOrder()[0]);
            array.Playback.Advance(30);
            Assert.IsTrue(array.Playback.Complete);
            CollectionAssert.AreEqual(items.OrderBy(x => x.Number), array.Items);
            array.SetProgram(ArraySortProgram.Preset(Algorithm.Quick, true));
            array.Playback.Advance(.25f);
            array.Clear(null);
            array.Playback.Advance(30);
            Assert.IsFalse(array.Playback.Busy);
            Assert.IsFalse(array.Playback.Complete);
            Assert.IsEmpty(array.Items);
        }

        [Test]
        public void OnlyPlaygroundArrayUsesSixSlotsAndBeltInput()
        {
            var spec = TestWorld.Spec("basic", FacilityTypeKeys.StorageBasic);
            spec.Capacity = 30;
            var normal = (StorageFacility)FacilityFactory.CreateDefault().Create(spec);
            Assert.AreEqual(30, normal.Container.Capacity);
            var catalog = TestWorld.Catalog();
            catalog.Add(spec);
            var s = new GameSession(new GameSessionSetup
            {
                IsPlayground = true, Catalog = catalog, Map = new MapLayout { Width=8, Height=6 },
                Days = new ScriptedDayProvider(System.Array.Empty<DaySettings>())
            });
            s.StartNewGame();
            Assert.AreEqual(BuildCheck.Ok,s.Placement.TryBuild(spec,new GridPos(3,2),Direction.Right,out var facility));
            Assert.AreEqual(BuildCheck.Ok,s.Placement.TryBuild(s.FindSpec("belt"),new GridPos(2,2),Direction.Right,out var belt));
            var array = (BasicContainer)((StorageFacility)facility).Container;
            Assert.AreEqual(6, array.Capacity);
            array.SetProgram(ArraySortProgram.Preset(Algorithm.Merge));
            for (int i = 0; i < 6; i++)
            {
                var item=TestItems.MakeItem(i+1,0,100,i%2==0?ItemType.B:ItemType.A);
                Assert.IsTrue(((BeltFacility)belt).TryAccept(item,Direction.Left));
                belt.Tick(1);
                Assert.AreSame(item,array.GetDisplayOrder()[i]);
                Assert.IsTrue(array.Playback.Arriving);
                array.Playback.Advance(1);
            }
            array.Playback.Advance(30);
            CollectionAssert.AreEqual(new[] {0,0,0,1,1,1},array.Items.Select(item=>item.Number));
        }
    }
}
