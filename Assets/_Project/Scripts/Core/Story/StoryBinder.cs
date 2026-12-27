using System;

namespace SevenDays.Core
{
    /// <summary>
    /// Nối sự kiện có sẵn với cốt truyện: xong R04 thì Nolan cầm đồng hồ; hội thoại xin lại thì trả; đủ bằng chứng từ ngày thứ hai thì
    /// mở câu hỏi với Rowan. Tính lại từ cờ gốc, idempotent, nên chạy lại sau khi nạp save vẫn đúng.
    /// </summary>
    public sealed class StoryBinder : IDisposable
    {
        readonly WorldState _world;
        readonly WatchTracker _watch;
        readonly TimeManager _time;
        readonly IDisposable[] _subs;

        public StoryBinder(EventBus bus, WorldState world, WatchTracker watch, TimeManager time)
        {
            _world = world; _watch = watch; _time = time;
            _subs = new[]
            {
                bus.Subscribe<FlagChanged>(e => { if (e.Value) Evaluate(); }),
                bus.Subscribe<DayPhaseChanged>(_ => Evaluate()),
                bus.Subscribe<AreaChanged>(_ => Evaluate()),
            };
        }

        public void Evaluate()
        {
            if (!_watch.TrapEnabled) return;
            if (_world.IsSet(StoryFlags.R04Done)) _watch.TakeByNolan();
            if (_world.IsSet(StoryFlags.WatchAskedBack))
            {
                _watch.ReturnToWrist();
                _world.Clear(StoryFlags.WatchAskedBack);
            }
            if (_time.Day >= 2) _world.Set(StoryFlags.DayTwo);
            if (_time.Day >= 3) _world.Set(StoryFlags.DayThree);
            bool evidence = _world.IsSet(StoryFlags.Page1) || _world.IsSet(StoryFlags.GuestBook) || _world.IsSet(StoryFlags.M05LogRead);
            if (evidence && _time.Day >= 2) _world.Set(StoryFlags.HasEvidence);
        }

        public void Dispose() { foreach (var s in _subs) s.Dispose(); }
    }
}
