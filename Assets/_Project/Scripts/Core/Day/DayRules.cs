using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Công tắc tutorial (cấu hình lúc chạy, không lưu).</summary>
    public sealed class TutorialSettings { public bool Enabled; }

    /// <summary>Thông báo ngắn trên HUD (sự kiện sáng…). UI chỉ đọc.</summary>
    public sealed class ToastState
    {
        public string Text = string.Empty;
        public float Until;
    }

    /// <summary>
    /// Tutorial 3 phút (GDD §6.x, Docs/10): trước "Ngày đầu tiên", R05 tại căn cứ; đồng hồ ngày đêm CHƯA chạy. Hoạt động khi
    /// bật, đang ở ngày 1 màn mở ngày, và R05 chưa xong. Bước hiện tại dẫn xuất từ cờ (một bước mỗi lần); S6.6 đặt các cờ bước.
    /// </summary>
    public static class TutorialRules
    {
        public const string R05Done = "R05Completed";

        public static readonly (string flag, string text)[] Steps =
        {
            ("Tut_AtBay", "Đến quả cầu năng lượng giữa cỗ máy và bấm phím E để sửa."),
            ("R05_LatchesOpen", "Mở các chốt khóa theo đúng trình tự."),
            (R05Done, "Tháo lõi cũ ra khỏi quả cầu năng lượng."),
        };

        public static bool IsActive(TutorialSettings s, TimeManager t, WorldState w)
            => s != null && s.Enabled && t.Day == 1 && t.Phase == DayPhase.DayOpening && !w.IsSet(new FlagId(R05Done));

        /// <summary>Hướng dẫn của bước chưa xong đầu tiên; null nếu đã xong hết.</summary>
        public static string CurrentStep(WorldState w)
        {
            foreach (var (flag, text) in Steps) if (!w.IsSet(new FlagId(flag))) return text;
            return null;
        }
    }

    public static class DayEventLogic
    {
        public static FlagId ShownFlag(string eventId) => new FlagId("DayEvent_" + eventId);

        /// <summary>Sự kiện sáng của ngày <paramref name="day"/> chưa hiện; đánh dấu đã hiện (đúng một lần, cả khi Continue).</summary>
        public static bool TryTrigger(DayEventCatalog cat, WorldState w, int day, out DayEventEntry ev)
        {
            ev = default;
            if (cat == null) return false;
            foreach (var e in cat.Events)
            {
                if (e.day != day || string.IsNullOrEmpty(e.id)) continue;
                if (!w.Set(ShownFlag(e.id))) continue;   // đã hiện
                ev = e; return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Ba mục tiêu nhẹ mỗi sáng (GDD §2.4): chính / tùy chọn / tò mò; hai mục sau rỗng khi đã làm xong. Dẫn xuất từ cờ tiến trình, không lưu, không phạt.
    /// Mục tiêu chính gói trong một câu: đến đâu, để làm gì; <see cref="Target"/> là đích cho dải mũi tên chỉ đường.
    /// </summary>
    public readonly struct DailyGoals
    {
        public const string Base = "BASE", Village = "A01";

        public readonly string Main, Optional, Curious;
        /// <summary>Khu có đích và khóa của đích ("npc:NPC02", "bay:M05"…); chỉ dùng trong mã, không hiện cho người chơi.</summary>
        public readonly string AreaId, Target;
        /// <summary>Số thứ tự nhiệm vụ chính, từ 1.</summary>
        public readonly int Number;
        /// <summary>"Nhiệm vụ 2: Đến gặp Felix ở khu định cư để xin hai công tắc".</summary>
        public string Label => $"Nhiệm vụ {Number}: {Main}";

        readonly struct Goal
        {
            public readonly int Number; public readonly string Text, Area, Target;
            public Goal(int number, string area, string target, string text) { Number = number; Area = area; Target = target; Text = text; }
        }

        DailyGoals(Goal m, string o, string c) { Number = m.Number; Main = m.Text; AreaId = m.Area; Target = m.Target; Optional = o; Curious = c; }

        /// <param name="inv">Túi đồ, để biết đã có vật liệu hay thành phẩm chưa. Bỏ trống (màn Tiếp tục) thì coi như chưa có.</param>
        public static DailyGoals Compute(WorldState w, KnowledgeState k, Inventory inv = null)
            => new DailyGoals(MainGoal(w, k, inv), FruitDone(w) ? string.Empty : "Hái quả phát sáng ở ngoại ô khu định cư (chỉ nở ban đêm)",
                !w.IsSet(StoryFlags.GuestBook) ? "Ghé thư viện nói chuyện với Rowan" : w.IsSet(StoryFlags.Page1) ? string.Empty : "Xem có điều gì lạ quanh kho sau xưởng");

        static bool FruitDone(WorldState w)
            => w.IsSet(GiftFlags.Oil) || (w.IsSet(new FlagId("Picked_A01_AUX01_1")) && w.IsSet(new FlagId("Picked_A01_AUX01_2")));

        static bool Done(WorldState w, string task) => w.IsSet(new FlagId(task + "Completed"));
        static int Have(Inventory inv, string item) => inv == null ? 0 : inv.TotalCount(new ItemId(item));

        /// <summary>Việc kế tiếp theo thứ tự ba hồi (GDD v3.4 §3.1), kèm số thứ tự. Một số thứ tự có thể gồm vài chặng (lấy đồ rồi mới lắp).</summary>
        static Goal MainGoal(WorldState w, KnowledgeState k, Inventory inv)
        {
            if (!Done(w, "R05")) return new Goal(1, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để tháo lõi cũ");
            if (!Done(w, "R17"))
            {
                if (w.IsSet(GiftFlags.Switches)) return new Goal(3, Base, "bay:M05", "Về căn cứ để thay hai công tắc ở bảng điều khiển");
                return w.IsSet(new FlagId("Met_NPC02"))
                    ? new Goal(2, Village, "switchbox", "Sửa chiếc hộp trước xưởng của Felix để nhận hai công tắc")
                    : new Goal(2, Village, "npc:NPC02", "Đến gặp Felix ở khu định cư để xin hai công tắc");
            }
            if (!k.HasBook(new BookId("BOOK01")))
                return w.IsSet(new FlagId("Q04_Accepted"))
                    ? new Goal(4, Village, "book:BOOK01", "Đến giá sách trước thư viện để đọc sổ tay cơ khí")
                    : new Goal(4, Village, "npc:NPC01", "Đến gặp Rowan ở thư viện khu định cư để hỏi sách cơ khí");
            if (!Done(w, "R03"))
            {
                if (!w.IsSet(GiftFlags.Alloy)) return new Goal(5, Village, "sampletable", "Đến bàn mẫu của Felix ở khu định cư để chọn tấm hợp kim");
                return Have(inv, "CRA02") > 0
                    ? new Goal(6, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để lắp bánh răng")
                    : new Goal(6, Base, "bench", "Đến bàn gia công ở căn cứ để làm bánh răng");
            }
            if (!Done(w, "R02")) return new Goal(7, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để hàn vết nứt");
            if (!Done(w, "R01"))
            {
                if (Have(inv, "CRA01") > 0) return new Goal(8, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để đặt tấm kết cấu");
                return Have(inv, "MAT01") >= 2
                    ? new Goal(8, Base, "bench", "Đến bàn gia công ở căn cứ để làm tấm kết cấu")
                    : new Goal(8, Village, "pickup:A01_SCRAP_", $"Đến bãi phế liệu cạnh xưởng Felix để tìm hai tấm kim loại tốt ({System.Math.Min(2, Have(inv, "MAT01"))}/2)");
            }
            bool shed = w.IsSet(VillageFlags.ShedOpened);
            if (!k.HasBook(new BookId("BOOK02")))
                return new Goal(9, Village, shed ? "book:BOOK02" : "shed", "Đến nhà kho sau xưởng Felix để lấy sổ tay bảng điều khiển");
            if (!Done(w, "R18"))
                return Have(inv, "COM04") > 0
                    ? new Goal(10, Base, "bay:M05", "Về căn cứ để lắp chip vào bảng điều khiển")
                    : new Goal(10, Village, shed ? "pickup:" + VillageFlags.ShedChipGroup : "shed", "Đến nhà kho sau xưởng Felix để tìm con chip");
            if (!Done(w, "R19")) return new Goal(11, Base, "bay:M05", "Đến bảng điều khiển ở căn cứ để gạt công tắc theo sổ tay");
            if (!Done(w, "R20")) return new Goal(12, Base, "bay:M05", "Đến bảng điều khiển ở căn cứ để khởi động bảng");
            if (!Done(w, "R04"))
            {
                if (w.IsSet(GiftFlags.Oil)) return new Goal(14, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để bôi trơn vòng quay");
                return w.IsSet(GiftFlags.HasTwoFruits)
                    ? new Goal(13, Village, "npc:NPC02", "Đến gặp Felix ở khu định cư để đổi hai quả phát sáng lấy dầu")
                    : new Goal(13, Village, "pickup:A01_AUX01_", $"Đến ngoại ô khu định cư vào buổi tối để hái hai quả phát sáng ({System.Math.Min(2, Have(inv, "AUX01"))}/2)");
            }
            if (!k.HasBook(new BookId("BOOK03"))) return new Goal(15, Village, "npc:NPC01", "Đến gặp Rowan ở khu định cư để hỏi sách về đá phát sáng");
            if (!Done(w, "R06"))
                return Have(inv, "MAT04") > 0
                    ? new Goal(16, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để đo và mài đá thành lõi mới")
                    : new Goal(16, Village, "pickup:A01_MAT04_", "Đến bãi đá phía bắc khu định cư để tìm đá năng lượng");
            if (!Done(w, "R07")) return new Goal(17, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để lắp lõi mới");
            return Done(w, "R08")
                ? new Goal(19, Base, "lever", "Đến cần khởi động ở căn cứ để khởi động cỗ máy")
                : new Goal(18, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để hiệu chỉnh lõi");
        }
    }
}
