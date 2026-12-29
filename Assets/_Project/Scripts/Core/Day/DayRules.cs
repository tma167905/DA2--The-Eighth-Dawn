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
    /// Việc đầu tiên sau đoạn mở đầu: xem qua ba bộ phận hỏng của cỗ máy để biết cần sửa gì, rồi các nhiệm vụ mới hiện. Mở một khoang là đã xem.
    /// Người chơi bỏ qua và đi làm việc khác trước (cả bản lưu cũ) thì không giữ lại.
    /// </summary>
    public static class InspectRules
    {
        public const string Title = "Kiểm tra ba bộ phận hỏng của cỗ máy";
        public static readonly string[] Modules = { "M02", "M01", "M05" };

        public static FlagId Seen(string moduleId) => new FlagId("Seen_" + moduleId);

        public static bool NeedsLook(WorldState w, string moduleId)
            => IsActive(w) && System.Array.IndexOf(Modules, moduleId) >= 0 && !w.IsSet(Seen(moduleId));

        public static int Count(WorldState w)
        {
            int n = 0;
            foreach (var m in Modules) if (w.IsSet(Seen(m))) n++;
            return n;
        }

        public static bool IsActive(WorldState w)
        {
            if (Count(w) == Modules.Length) return false;
            if (w.IsSet(new FlagId("R05Completed")) && !w.IsSet(Seen("M02"))) return false;   // bản lưu từ trước khi có bước kiểm tra
            foreach (var f in new[] { "Met_NPC01", "Met_NPC02", "Book_BOOK01", "R17Completed" }) if (w.IsSet(new FlagId(f))) return false;
            return true;
        }

        public static string Label(WorldState w) => $"{Title} ({Count(w)}/{Modules.Length})";
    }

    /// <summary>
    /// Lời nhờ của Nolan sau khi lắp lõi (R07): sang khu định cư mời Rowan và Felix. Là cái bẫy: chỉ mở đúng lúc đồng hồ không ở trên tay,
    /// tức đi theo thì gặp kết thúc "Bị bỏ lại" (<see cref="EndingRules.LeavesWatchBehind"/>). Lấy lại đồng hồ hoặc biết sự thật thì mất.
    /// </summary>
    public static class InviteRules
    {
        public static bool IsOpen(WorldState w)
            => w.IsSet(new FlagId("R07Completed")) && !w.IsSet(StoryFlags.TrapDone) && !w.IsSet(StoryFlags.TruthKnown)
               && (w.IsSet(StoryFlags.WatchNolanHas) || (w.IsSet(StoryFlags.WatchInSlot) && w.IsSet(StoryFlags.SlotBaited)));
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

        /// <summary>Một nhiệm vụ đang làm được. Số thứ tự cố định theo cốt truyện nên các nhiệm vụ mở song song có thể không liền số.</summary>
        public readonly struct Goal
        {
            public readonly int Number; public readonly string Text, Area, Target;
            public string Label => $"Nhiệm vụ {Number}: {Text}";
            public Goal(int number, string area, string target, string text) { Number = number; Area = area; Target = target; Text = text; }
        }

        DailyGoals(Goal m, string o, string c) { Number = m.Number; Main = m.Text; AreaId = m.Area; Target = m.Target; Optional = o; Curious = c; }

        /// <param name="inv">Túi đồ, để biết đã có vật liệu hay thành phẩm chưa. Bỏ trống (màn Tiếp tục) thì coi như chưa có.</param>
        public static DailyGoals Compute(WorldState w, KnowledgeState k, Inventory inv = null)
            => new DailyGoals(Open(w, k, inv)[0], FruitDone(w) ? string.Empty : "Hái quả phát sáng ở ngoại ô khu định cư (chỉ nở ban đêm)",
                !w.IsSet(StoryFlags.GuestBook) ? "Ghé thư viện nói chuyện với Rowan" : w.IsSet(StoryFlags.Page1) ? string.Empty : "Xem có điều gì lạ quanh kho sau xưởng");

        static bool FruitDone(WorldState w)
            => w.IsSet(GiftFlags.Oil) || (w.IsSet(new FlagId("Picked_A01_AUX01_1")) && w.IsSet(new FlagId("Picked_A01_AUX01_2")));

        static bool Done(WorldState w, string task) => w.IsSet(new FlagId(task + "Completed"));
        static int Have(Inventory inv, string item) => inv == null ? 0 : inv.TotalCount(new ItemId(item));

        /// <summary>
        /// Mọi nhiệm vụ chính làm được ngay bây giờ, theo thứ tự ba hồi (GDD v3.4 §3.1); không bao giờ rỗng. Chỉ giấu nhiệm vụ còn thiếu
        /// điều kiện thật (sách, việc sửa trước, đồ xin được). Một số thứ tự có thể gồm vài chặng (lấy đồ rồi mới lắp).
        /// </summary>
        public static List<Goal> Open(WorldState w, KnowledgeState k, Inventory inv = null)
        {
            var open = new List<Goal>();
            void Add(int number, string area, string target, string text) => open.Add(new Goal(number, area, target, text));
            bool r01 = Done(w, "R01"), r02 = Done(w, "R02"), r03 = Done(w, "R03"), r04 = Done(w, "R04"), r05 = Done(w, "R05");
            bool r17 = Done(w, "R17"), r18 = Done(w, "R18"), r19 = Done(w, "R19"), r20 = Done(w, "R20");
            bool book1 = k.HasBook(new BookId("BOOK01")), book2 = k.HasBook(new BookId("BOOK02")), book3 = k.HasBook(new BookId("BOOK03"));
            bool switches = w.IsSet(GiftFlags.Switches), alloy = w.IsSet(GiftFlags.Alloy), shed = w.IsSet(VillageFlags.ShedOpened);

            if (!r05) Add(1, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để tháo lõi cũ");

            if (!switches && !(r17 && r02))   // hộp của Felix còn cho hợp chất hàn, cần ở nhiệm vụ 7
            {
                if (w.IsSet(new FlagId("Met_NPC02"))) Add(2, Village, "switchbox", "Sửa chiếc hộp trước xưởng của Felix để nhận hai công tắc");
                else Add(2, Village, "npc:NPC02", "Đến gặp Felix ở khu định cư để xin hai công tắc");
            }
            else if (!r17) Add(3, Base, "bay:M05", "Về căn cứ để thay hai công tắc ở bảng điều khiển");

            if (!book1)
            {
                if (w.IsSet(new FlagId("Q04_Accepted"))) Add(4, Village, "book:BOOK01", "Đến giá sách trước thư viện để đọc sổ tay cơ khí");
                else Add(4, Village, "npc:NPC01", "Đến gặp Rowan ở thư viện khu định cư để hỏi sách cơ khí");
            }

            if (!r03)
            {
                if (Have(inv, "CRA02") > 0) { if (book1) Add(6, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để lắp bánh răng"); }
                else if (alloy || AlloyTrial.IsCarrying(w)) Add(6, Base, "bench", "Đến bàn gia công ở căn cứ để làm bánh răng");
                else if (AlloyTrial.NeedsSwap(w)) Add(5, Village, "sampletable", "Quay lại bàn mẫu của Felix để đổi tấm kim loại khác");
                else Add(5, Village, "sampletable", "Đến bàn mẫu của Felix ở khu định cư để chọn tấm hợp kim");
            }
            if (!r02 && book1 && switches) Add(7, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để hàn vết nứt");
            if (!r01 && r03)   // sau bánh răng: hai việc dùng chung kim loại
            {
                int plates = Have(inv, "MAT01") + (AlloyTrial.IsCarrying(w) ? 1 : 0);
                if (Have(inv, "CRA01") > 0) { if (r02) Add(8, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để đặt tấm kết cấu"); }
                else if (plates >= 2) Add(8, Base, "bench", "Đến bàn gia công ở căn cứ để làm tấm kết cấu");
                // Bánh răng làm bằng phế liệu mà chưa lấy tấm của Felix: bãi đã hết thì tấm còn thiếu nằm ở bàn mẫu.
                else if (!alloy && ScrapYard.IsEmpty(w)) Add(8, Village, "sampletable", $"Đến bàn mẫu của Felix để lấy thêm tấm kim loại ({plates}/2)");
                else Add(8, Village, "pickup:A01_SCRAP_", $"Đến bãi phế liệu cạnh xưởng Felix để tìm hai tấm kim loại tốt ({plates}/2)");
            }

            if (!book2)
            {
                if (book1 && switches) Add(9, Village, shed ? "book:BOOK02" : "shed", "Đến nhà kho sau xưởng Felix để lấy sổ tay bảng điều khiển");
            }
            else if (!r18)
            {
                if (Have(inv, "COM04") > 0) Add(10, Base, "bay:M05", "Về căn cứ để lắp chip vào bảng điều khiển");
                else Add(10, Village, shed ? "pickup:" + VillageFlags.ShedChipGroup : "shed", "Đến nhà kho sau xưởng Felix để tìm con chip");
            }
            else if (r17 && !r19) Add(11, Base, "bay:M05", "Đến bảng điều khiển ở căn cứ để gạt công tắc theo sổ tay");
            else if (r19 && !r20) Add(12, Base, "bay:M05", "Đến bảng điều khiển ở căn cứ để khởi động bảng");

            if (!r04)
            {
                bool ready = r01 && r02 && r03 && r20;
                if (!w.IsSet(GiftFlags.Oil))
                {
                    // Trước đó quả phát sáng đã có ở mục Tùy chọn.
                    if (w.IsSet(GiftFlags.HasTwoFruits)) Add(13, Village, "npc:NPC02", "Đến gặp Felix ở khu định cư để đổi hai quả phát sáng lấy dầu");
                    else if (r03) Add(13, Village, "pickup:A01_AUX01_", $"Đến ngoại ô khu định cư vào buổi tối để hái hai quả phát sáng ({System.Math.Min(2, Have(inv, "AUX01"))}/2)");
                }
                else if (ready) Add(14, Base, "bay:M01", "Đến cụm bánh răng ở căn cứ để bôi trơn vòng quay");
                return open;
            }

            if (!book3) Add(15, Village, "npc:NPC01", "Đến gặp Rowan ở khu định cư để hỏi sách về đá phát sáng");
            if (!Done(w, "R06"))
            {
                if (Have(inv, "MAT04") == 0) Add(16, Village, "pickup:A01_MAT04_", "Đến bãi đá phía bắc khu định cư để tìm đá năng lượng");
                else if (book3) Add(16, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để đo và mài đá thành lõi mới");
                return open;
            }
            if (!Done(w, "R07")) { if (r05) Add(17, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để lắp lõi mới"); }
            else if (!Done(w, "R08")) { if (book3) Add(18, Base, "bay:M02", "Đến quả cầu năng lượng ở căn cứ để hiệu chỉnh lõi"); }
            else Add(19, Base, "lever", "Đến cần khởi động ở căn cứ để khởi động cỗ máy");
            if (InviteRules.IsOpen(w)) Add(20, Village, "npc:NPC01", "Sang khu định cư mời Rowan và Felix tới xem máy chạy");
            return open;
        }
    }

    /// <summary>
    /// Số thứ tự người chơi thấy: đánh theo lúc nhiệm vụ hiện ra, việc cũ giữ nguyên chỗ và số, việc mới xếp cuối với số kế tiếp.
    /// Khác với <see cref="DailyGoals.Goal.Number"/> trong mã, vốn cố định theo cốt truyện. Lưu bằng cờ nên nạp lại vẫn đúng thứ tự.
    /// </summary>
    public static class GoalLog
    {
        const string Open = "GoalNo_", Last = "GoalLast_";

        static FlagId Entry(int goal, int number) => new FlagId(Open + goal + "_" + number);

        static Dictionary<int, int> Read(WorldState w, out int last)
        {
            var numbers = new Dictionary<int, int>(); var flags = new List<string>();
            last = 0;
            w.Collect(Last, flags);
            foreach (var f in flags) if (int.TryParse(f.Substring(Last.Length), out int n)) last = System.Math.Max(last, n);
            flags.Clear(); w.Collect(Open, flags);
            foreach (var f in flags)
            {
                var p = f.Substring(Open.Length).Split('_');
                if (p.Length == 2 && int.TryParse(p[0], out int goal) && int.TryParse(p[1], out int n)) { numbers[goal] = n; last = System.Math.Max(last, n); }
            }
            return numbers;
        }

        /// <summary>Các nhiệm vụ đang mở, đã đánh số và xếp theo lúc hiện ra. Chỉ đọc.</summary>
        public static List<DailyGoals.Goal> Numbered(WorldState w, List<DailyGoals.Goal> open)
        {
            var numbers = Read(w, out int last);
            var list = new List<DailyGoals.Goal>(open.Count);
            foreach (var g in open) list.Add(new DailyGoals.Goal(numbers.TryGetValue(g.Number, out int n) ? n : ++last, g.Area, g.Target, g.Text));
            list.Sort((a, b) => a.Number.CompareTo(b.Number));
            return list;
        }

        /// <summary>Ghi lại số của việc mới, bỏ số của việc đã xong. Việc xong rồi mở lại thì tính là việc mới.</summary>
        public static void Sync(WorldState w, List<DailyGoals.Goal> open)
        {
            var numbers = Read(w, out int last);
            int before = last;
            foreach (var kv in numbers) if (!open.Exists(g => g.Number == kv.Key)) w.Clear(Entry(kv.Key, kv.Value));
            foreach (var g in open) if (!numbers.ContainsKey(g.Number)) w.Set(Entry(g.Number, ++last));
            if (last == before && w.IsSet(new FlagId(Last + last))) return;
            w.Clear(new FlagId(Last + before));
            w.Set(new FlagId(Last + last));
        }
    }
}
