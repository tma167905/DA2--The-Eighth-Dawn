namespace SevenDays.Core
{
    /// <summary>Thao tác trong khoang sửa chữa mà lớp âm thanh quan tâm. Gameplay không phụ thuộc người nghe.</summary>
    public enum RepairSoundAction { Grab, Release, Step, Error, HoldStart, HoldStop }

    public readonly struct RepairFeedback
    {
        public readonly string TaskId;
        public readonly string PartKind;
        public readonly RepairSoundAction Action;
        public RepairFeedback(string taskId, string partKind, RepairSoundAction action) { TaskId = taskId; PartKind = partKind; Action = action; }
    }

    /// <summary>Luật chọn âm thanh thuần (GDD §9.5).</summary>
    public static class AudioRules
    {
        public const string MenuArea = "BASE";

        public static bool IsNight(DayPhase phase) => phase == DayPhase.Night;

        /// <summary>Mã mô-đun nếu việc vừa xong làm mô-đun đó hoàn tất; ngược lại null.</summary>
        public static string ModuleCompletedBy(MachineState machine, string taskId)
        {
            if (machine == null) return null;
            string module = null;
            foreach (var t in machine.Tasks) if (t.id == taskId) { module = t.module; break; }
            if (module == null) return null;
            foreach (var t in machine.Tasks) if (t.module == module && !machine.IsCompleted(t.id)) return null;
            return module;
        }
    }
}
