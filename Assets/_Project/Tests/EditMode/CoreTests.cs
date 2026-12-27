using System.Collections.Generic;
using NUnit.Framework;
using SevenDays.Core;
using SevenDays.Data;

namespace SevenDays.Tests.EditMode
{
    public class GameStateStackTests
    {
        [Test]
        public void SetBase_ChangesCurrent_AndRaisesChanged()
        {
            var s = new GameStateStack();
            GameState prev = GameState.Ended, now = GameState.Ended;
            s.Changed += (p, n) => { prev = p; now = n; };
            Assert.IsTrue(s.SetBase(GameState.Playing));
            Assert.AreEqual(GameState.Boot, prev);
            Assert.AreEqual(GameState.Playing, now);
        }

        [Test]
        public void Remove_TakesOverlayEvenWhenNotOnTop()
        {
            var s = new GameStateStack(GameState.Playing);
            s.Push(GameState.Cutscene);
            s.Push(GameState.Loading);
            Assert.IsFalse(s.Pop(GameState.Cutscene));          // Pop chỉ gỡ đỉnh
            Assert.IsTrue(s.Remove(GameState.Cutscene));        // Remove gỡ được lớp ở dưới
            Assert.AreEqual(GameState.Loading, s.Current);
            Assert.IsTrue(s.Remove(GameState.Loading));
            Assert.AreEqual(GameState.Playing, s.Current);
            Assert.IsFalse(s.Remove(GameState.Playing));        // không gỡ trạng thái nền
        }

        [Test]
        public void Overlay_PushPop_ReturnsToPreviousState()
        {
            var s = new GameStateStack(GameState.Repair);
            Assert.IsTrue(s.Push(GameState.Reading));
            Assert.AreEqual(GameState.Reading, s.Current);
            Assert.IsTrue(s.Pop(GameState.Reading));
            Assert.AreEqual(GameState.Repair, s.Current);
        }

        [Test]
        public void Push_NonOverlay_IsRejected()
        {
            var s = new GameStateStack(GameState.Playing);
            Assert.IsFalse(s.Push(GameState.Repair));
            Assert.AreEqual(GameState.Playing, s.Current);
        }

        [Test]
        public void Pop_WrongOrBase_IsRejected()
        {
            var s = new GameStateStack(GameState.Playing);
            Assert.IsFalse(s.Pop(GameState.Playing));
            s.Push(GameState.Dialogue);
            Assert.IsFalse(s.Pop(GameState.Reading));
            Assert.AreEqual(GameState.Dialogue, s.Current);
        }

        [Test]
        public void Ended_IsFinal()
        {
            var s = new GameStateStack(GameState.Playing);
            s.SetBase(GameState.Ended);
            Assert.IsFalse(s.SetBase(GameState.Playing));
            Assert.IsFalse(s.Push(GameState.Paused));
            Assert.AreEqual(GameState.Ended, s.Current);
        }

        [Test]
        public void SetBase_ClearsOverlays()
        {
            var s = new GameStateStack(GameState.Playing);
            s.Push(GameState.Paused);
            s.SetBase(GameState.Repair);
            Assert.AreEqual(1, s.Depth);
            Assert.AreEqual(GameState.Repair, s.Current);
        }
    }

    public class GameStateRulesTests
    {
        [TestCase(GameState.Playing, true)]
        [TestCase(GameState.Repair, true)]
        [TestCase(GameState.Activation, true)]
        [TestCase(GameState.Paused, false)]
        [TestCase(GameState.Reading, false)]
        [TestCase(GameState.Dialogue, false)]
        [TestCase(GameState.Cutscene, false)]
        [TestCase(GameState.Loading, false)]
        [TestCase(GameState.Resolving, false)]
        [TestCase(GameState.Ended, false)]
        public void Clock_RunsOnlyWhenGameplayStates(GameState state, bool expected)
        {
            Assert.AreEqual(expected, GameStateRules.IsClockRunning(state));
        }

        [Test]
        public void Reading_OverRepair_StopsClock_ThenResumes()
        {
            var s = new GameStateStack(GameState.Repair);
            s.Push(GameState.Reading);
            Assert.IsFalse(GameStateRules.IsClockRunning(s.Current));
            s.Pop(GameState.Reading);
            Assert.IsTrue(GameStateRules.IsClockRunning(s.Current));
        }

        [Test]
        public void InputContext_Mapping()
        {
            Assert.AreEqual(InputContext.Exploration, GameStateRules.InputContextFor(GameState.Playing));
            Assert.AreEqual(InputContext.Interaction, GameStateRules.InputContextFor(GameState.Repair));
            Assert.AreEqual(InputContext.Blocked, GameStateRules.InputContextFor(GameState.Loading));
            Assert.AreEqual(InputContext.Blocked, GameStateRules.InputContextFor(GameState.Cutscene));
        }
    }

    public class EventBusTests
    {
        struct Ping { public int Value; }

        [Test]
        public void Publish_DeliversToSubscribers_UntilDisposed()
        {
            var bus = new EventBus();
            int sum = 0;
            var sub = bus.Subscribe<Ping>(p => sum += p.Value);
            bus.Publish(new Ping { Value = 2 });
            sub.Dispose();
            bus.Publish(new Ping { Value = 5 });
            Assert.AreEqual(2, sum);
            Assert.AreEqual(0, bus.HandlerCount<Ping>());
        }

        [Test]
        public void Unsubscribe_DuringPublish_IsSafe()
        {
            var bus = new EventBus();
            int calls = 0;
            System.IDisposable sub = null;
            sub = bus.Subscribe<Ping>(_ => { calls++; sub.Dispose(); });
            bus.Subscribe<Ping>(_ => calls++);
            bus.Publish(new Ping());
            bus.Publish(new Ping());
            Assert.AreEqual(3, calls); // lần 1: 2 handler; lần 2: còn 1
        }
    }

    public class ServiceRegistryTests
    {
        [Test]
        public void Register_Get_And_Missing()
        {
            var r = new ServiceRegistry();
            var bus = new EventBus();
            r.Register(bus);
            Assert.AreSame(bus, r.Get<EventBus>());
            Assert.IsFalse(r.TryGet<GameStateStack>(out _));
            Assert.Throws<System.InvalidOperationException>(() => r.Get<GameStateStack>());
        }
    }

    public class IdTests
    {
        [Test]
        public void Ids_AreOrdinalEqual_AndTyped()
        {
            Assert.AreEqual(new ItemId("MAT01"), new ItemId("MAT01"));
            Assert.AreNotEqual(new ItemId("MAT01"), new ItemId("mat01"));
            Assert.IsTrue(new TaskId().IsEmpty);
            var set = new HashSet<TaskId> { new TaskId("R05"), new TaskId("R05") };
            Assert.AreEqual(1, set.Count);
        }
    }
}
