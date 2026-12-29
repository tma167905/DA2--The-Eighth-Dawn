using System.Collections.Generic;
using SevenDays.Data;
using SevenDays.Save;

namespace SevenDays.Core
{
    /// <summary>
    /// Tóm tắt 3 dòng cho nút Continue (S6.7): ngày/pha · khu + T · mục tiêu. KHÔNG chứa đáp án câu đố hay bước dở chi tiết (GDD §11.5).
    /// Thuần hàm trên SaveData; mọi giá trị tính lại từ trạng thái gốc.
    /// </summary>
    public static class ContinueSummary
    {
        public static string[] Build(SaveData d, IEnumerable<RepairTaskEntry> tasks)
        {
            var world = new WorldState();
            world.Restore(d.Flags ?? new List<string>());
            var goals = GoalLog.Numbered(world, DailyGoals.Open(world, new KnowledgeState(world)));

            int units = 0;
            if (tasks != null && d.Repair != null)
            {
                var w = new Dictionary<string, int>();
                foreach (var t in tasks) w[t.id] = t.weightUnits;
                foreach (var r in d.Repair)
                    if (r != null && (RepairStatus)r.Status == RepairStatus.Completed && w.TryGetValue(r.Id, out var u)) units += u;
            }

            var phase = (DayPhase)d.Phase;
            string when = phase == DayPhase.Night ? "Tối" : phase == DayPhase.Day ? "Sáng" : phase == DayPhase.DayEnd ? "Kết ngày" : "Mở ngày";
            int day = System.Math.Max(1, System.Math.Min(TimeManager.TotalDays, d.Day));   // cùng cách TimeManager đọc bản lưu cũ 7 ngày
            int left = (int)System.Math.Max(0f, d.PhaseRemaining);
            string line1 = phase == DayPhase.Day || phase == DayPhase.Night
                ? $"Ngày {day} · {when} · còn {left / 60:0}:{left % 60:00}"
                : $"Ngày {day} · {when}";
            string line2 = $"{(d.AreaId == "A01" ? "Khu định cư" : "Căn cứ")} · Máy T = {units / 100f:0.00} %";
            string line3 = InspectRules.IsActive(world) ? InspectRules.Label(world) : goals[0].Label;
            return new[] { line1, line2, line3 };
        }
    }

    /// <summary>
    /// Cờ cổng THẬT (S6.7, GDD §3.1/Docs/04): đích đã mở giữ vĩnh viễn nên chỉ Set, không Clear.
    /// A02DestinationUnlocked = Clue_CL03 + A02RingsSolved (câu đố ba vòng quay — P2; cờ này tạm do DEV/F2 hoặc P2 đặt).
    /// A03Unlocked = Clue_CL05 + Q08Completed (Q08 ở A02 — P2). BASE không cần cờ (D-016).
    /// </summary>
    public static class GateRules
    {
        public const string A02Unlocked = "A02DestinationUnlocked", A03Unlocked = "A03Unlocked", A02Rings = "A02RingsSolved";

        public static bool A02Ready(WorldState w) => w.IsSet(new FlagId("Clue_CL03")) && w.IsSet(new FlagId(A02Rings));
        public static bool A03Ready(WorldState w) => w.IsSet(new FlagId("Clue_CL05")) && w.IsSet(new FlagId("Q08Completed"));

        /// <summary>Tính lại từ cờ gốc và bật cờ cổng còn thiếu. Idempotent; trả về số cờ vừa bật.</summary>
        public static int Evaluate(WorldState w)
        {
            int n = 0;
            if (A02Ready(w) && !w.IsSet(new FlagId(A02Unlocked))) { w.Set(new FlagId(A02Unlocked)); n++; }
            if (A03Ready(w) && !w.IsSet(new FlagId(A03Unlocked))) { w.Set(new FlagId(A03Unlocked)); n++; }
            return n;
        }
    }

    /// <summary>Gọi GateRules.Evaluate mỗi khi một cờ đổi (và một lần khi tạo, cho trường hợp Continue).</summary>
    public sealed class GateBinder : System.IDisposable
    {
        readonly System.IDisposable _sub;
        readonly WorldState _world;
        public GateBinder(EventBus bus, WorldState world)
        {
            _world = world;
            _sub = bus.Subscribe<FlagChanged>(e => { if (e.Value) GateRules.Evaluate(_world); });
            GateRules.Evaluate(world);
        }
        public void Dispose() => _sub.Dispose();
    }
}
