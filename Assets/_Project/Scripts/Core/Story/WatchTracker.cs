namespace SevenDays.Core
{
    /// <summary>Đồng hồ của Casper đang ở đâu.</summary>
    public enum WatchLocation { OnWrist = 0, OnTable, NolanHas, InSlot }

    /// <summary>
    /// Vị trí đồng hồ và hai lần nó rời tay Casper (GDD v3.4 §9.1–9.2). Là LỚP MỎNG trên <see cref="WorldState"/>: vị trí suy ra từ cờ,
    /// không có cờ nào bật nghĩa là trên tay, nên save cũ vẫn đọc đúng. Mọi bước đi sai thứ tự trả false và không đổi gì.
    /// </summary>
    public sealed class WatchTracker
    {
        readonly WorldState _world;

        /// <param name="trapEnabled">false khi chưa có dữ liệu cốt truyện: đồng hồ luôn ở trên tay, R04/R08 chạy như cũ.</param>
        public WatchTracker(WorldState world, bool trapEnabled = true) { _world = world; TrapEnabled = trapEnabled; }

        public bool TrapEnabled { get; }

        public WatchLocation Location
        {
            get
            {
                if (!TrapEnabled) return WatchLocation.OnWrist;
                if (_world.IsSet(StoryFlags.WatchInSlot)) return WatchLocation.InSlot;
                if (_world.IsSet(StoryFlags.WatchNolanHas)) return WatchLocation.NolanHas;
                return _world.IsSet(StoryFlags.WatchOnTable) ? WatchLocation.OnTable : WatchLocation.OnWrist;
            }
        }

        public bool OnWrist => Location == WatchLocation.OnWrist;
        public bool TrapDone => _world.IsSet(StoryFlags.TrapDone);

        /// <summary>R08 chạy thử được: đồng hồ đã cắm vào khe, hoặc đã qua đối chất và Casper tự giữ.</summary>
        public bool SlotReady => !TrapEnabled || Location == WatchLocation.InSlot || (TrapDone && OnWrist);

        /// <summary>Lần 1, bước 1: dầu đổ lên đồng hồ, Casper đặt nó xuống bàn. Chỉ xảy ra một lần.</summary>
        public bool Spill()
        {
            if (!TrapEnabled || TrapDone || !OnWrist || !_world.Set(StoryFlags.WatchSpilled)) return false;
            return _world.Set(StoryFlags.WatchOnTable);
        }

        /// <summary>Lần 1, bước 2: Nolan cầm đồng hồ đi.</summary>
        public bool TakeByNolan()
        {
            if (Location != WatchLocation.OnTable) return false;
            _world.Set(StoryFlags.WatchNolanHas);
            return _world.Clear(StoryFlags.WatchOnTable);
        }

        /// <summary>Người chơi nhận ra đồng hồ không còn (bấm Q, bấm vào vệt dầu, hoặc khe định vị báo trống).</summary>
        public bool NoticeMissing() => Location == WatchLocation.NolanHas && _world.Set(StoryFlags.WatchNoticed);

        /// <summary>Lần 2: cắm đồng hồ vào khe định vị của R08.</summary>
        public bool InsertIntoSlot() => TrapEnabled && !TrapDone && OnWrist && _world.Set(StoryFlags.WatchInSlot);

        /// <summary>Đeo lại đồng hồ từ bất kỳ đâu. true nếu trước đó nó không ở trên tay.</summary>
        public bool ReturnToWrist()
        {
            bool changed = _world.Clear(StoryFlags.WatchOnTable);
            changed |= _world.Clear(StoryFlags.WatchNolanHas);
            changed |= _world.Clear(StoryFlags.WatchInSlot);
            return changed;
        }
    }
}
