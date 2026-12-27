using SevenDays.Save;
using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>Chuyển đổi trạng thái runtime ⇄ DTO lưu. Không chứa logic game; mọi thứ dẫn xuất được tính lại khi nạp.</summary>
    public static class SaveMapper
    {
        public static SaveData Capture(TimeManager time, WorldState world, PlacementSeed seed, Inventory inventory, string areaId, Vector3 playerPos, float playerYaw, MachineState machine = null)
        {
            var t = time.Snapshot();
            return new SaveData
            {
                Day = t.Day, Phase = (int)t.Phase, PhaseRemaining = t.PhaseRemaining,
                PaceDaySeconds = t.PaceDaySeconds, PaceNightSeconds = t.PaceNightSeconds,
                HasPendingPace = t.HasPending, PendingDaySeconds = t.PendingDaySeconds, PendingNightSeconds = t.PendingNightSeconds,
                ActiveSeconds = t.ActiveSeconds, SkippedSeconds = t.SkippedSeconds, WarnedFired = t.WarnedFired,
                Flags = world.Snapshot(),
                PlacementSeed = seed.Value,
                Inventory = inventory.Snapshot(),
                Repair = machine != null ? machine.Snapshot() : new System.Collections.Generic.List<RepairTaskDto>(),
                AreaId = areaId ?? string.Empty,
                PlayerX = playerPos.x, PlayerY = playerPos.y, PlayerZ = playerPos.z, PlayerYaw = playerYaw,
            };
        }

        /// <summary>Áp thời gian + cờ + seed. (Khu và vị trí do tầng Presentation xử lý.)</summary>
        public static void Apply(SaveData d, TimeManager time, WorldState world, PlacementSeed seed, Inventory inventory, MachineState machine = null)
        {
            time.Restore(new TimeSnapshot
            {
                Day = d.Day, Phase = (DayPhase)d.Phase, PhaseRemaining = d.PhaseRemaining,
                PaceDaySeconds = d.PaceDaySeconds, PaceNightSeconds = d.PaceNightSeconds,
                HasPending = d.HasPendingPace, PendingDaySeconds = d.PendingDaySeconds, PendingNightSeconds = d.PendingNightSeconds,
                ActiveSeconds = d.ActiveSeconds, SkippedSeconds = d.SkippedSeconds, WarnedFired = d.WarnedFired,
            });
            world.Restore(d.Flags ?? new System.Collections.Generic.List<string>());
            seed.Restore(d.PlacementSeed);
            inventory.Restore(d.Inventory);
            machine?.Restore(d.Repair);   // sau world.Restore: cờ phản chiếu tính lại từ trạng thái gốc
        }
    }
}
