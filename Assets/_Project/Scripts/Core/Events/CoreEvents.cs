namespace SevenDays.Core
{
    /// <summary>Phát khi trạng thái toàn cục (Current) đổi.</summary>
    public readonly struct GameStateChanged
    {
        public readonly GameState Previous;
        public readonly GameState Current;
        public GameStateChanged(GameState previous, GameState current) { Previous = previous; Current = current; }
    }
}

namespace SevenDays.Core
{
    /// <summary>Pha ngày/đêm đổi (kể cả sang kết ngày / hết giờ).</summary>
    public readonly struct DayPhaseChanged
    {
        public readonly int Day;
        public readonly DayPhase Previous;
        public readonly DayPhase Current;
        public DayPhaseChanged(int day, DayPhase previous, DayPhase current) { Day = day; Previous = previous; Current = current; }
    }

    /// <summary>HUD báo trước: 60 s trước tối / 30 s trước sáng.</summary>
    public readonly struct DayPhaseWarning
    {
        public readonly DayPhase Upcoming;
        public readonly float SecondsLeft;
        public DayPhaseWarning(DayPhase upcoming, float secondsLeft) { Upcoming = upcoming; SecondsLeft = secondsLeft; }
    }

    /// <summary>Hết quỹ giờ (hết đêm cuối hoặc từ bỏ). StoryDirector xử lý → kết thúc BE.</summary>
    public readonly struct TimeExpired { }
}
