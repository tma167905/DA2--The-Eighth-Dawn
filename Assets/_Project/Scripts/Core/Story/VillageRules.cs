using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Cờ của hai nhiệm vụ ở xưởng Felix và cái kho (GDD v3.4 §3.3). Q01/Q02 xong thì bật cờ quà tương ứng để <see cref="GiftBinder"/> trao đồ.
    /// </summary>
    public static class VillageFlags
    {
        public static readonly FlagId Q01Done = new FlagId("Q01_Completed");
        public static readonly FlagId Q02Done = new FlagId("Q02_Completed");
        /// <summary>Đã mở cửa kho sau xưởng (cần Q02 và BOOK01).</summary>
        public static readonly FlagId ShedOpened = new FlagId("Kho_Opened");
        /// <summary>Nhờ Nolan vào kho lấy chip: nhận chip và BOOK02, bỏ lỡ Trang 1.</summary>
        public static readonly FlagId NolanFetchedChip = new FlagId("Gift_NolanChip");
        public const string ShedChipGroup = "A01_COM04_1";
        public static readonly FlagId ShedChipPicked = new FlagId("Picked_" + ShedChipGroup);
        public static readonly FlagId Book01 = new FlagId("Book_BOOK01");
    }

    /// <summary>Q01 (GDD v3.4 §3.3, bậc 1): ba mẫu trên bàn Felix, chịu lực 45 / 82 / 60; chọn mẫu ≥ 70.</summary>
    public static class AlloyTest
    {
        public const int MinStrength = 70;

        public readonly struct Sample
        {
            public readonly string Name; public readonly int Strength;
            public Sample(string name, int strength) { Name = name; Strength = strength; }
            public bool Passes => Strength >= MinStrength;
        }

        /// <summary>Mẫu đầu sáng bóng nhất nhưng yếu nhất: Felix gợi ý nhầm (§8.2).</summary>
        public static readonly Sample[] Samples =
        {
            new Sample("Tấm sáng bóng", 45), new Sample("Tấm xám mờ", 82), new Sample("Tấm sẫm màu", 60),
        };

        public static bool Passes(int strength) => strength >= MinStrength;
    }

    /// <summary>Q02 (GDD v3.4 §3.3, bậc 1): hộp có hai núm A, B (0–3); tổng là 5 và B hơn A một nấc.</summary>
    public static class SwitchBox
    {
        public const int Max = 3;
        public static bool Solved(int a, int b) => a + b == 5 && b == a + 1;
    }

    /// <summary>Bãi phế liệu (GDD v3.4 §3.3, bậc 3): năm điểm, chỉ hai mẫu đạt chịu lực ≥ 70. Phải tự quét.</summary>
    public static class ScrapYard
    {
        public static readonly int[] Strengths = { 52, 78, 40, 85, 63 };
        public static string Group(int index) => "A01_SCRAP_" + (index + 1);
    }

    /// <summary>
    /// Đoạn mở đầu (GDD v3.4 §6): trước "Ngày đầu tiên" người chơi đi lại được nhưng đồng hồ chưa chạy, tới khi đọc xong nhật ký trên bàn
    /// sửa chữa và nghe Nolan nói. Chỉ có khi có dữ liệu cốt truyện.
    /// </summary>
    public static class PrologueRules
    {
        public static readonly FlagId OpeningSeen = new FlagId("Opening_Seen");
        /// <summary>Đã xong đoạn sau nhật ký: mở "Ngày đầu tiên".</summary>
        public static readonly FlagId Done = new FlagId("Prologue_Done");

        public static bool IsActive(bool storyEnabled, TimeManager t, WorldState w)
            => storyEnabled && t.Day == 1 && t.Phase == DayPhase.DayOpening && !w.IsSet(Done);

        public static string Hint(WorldState w)
            => w.IsSet(StoryFlags.DiaryRead) ? null : "Nhiệm vụ: Đến chiếc bàn trước cỗ máy và mở quyển sổ";
    }

    /// <summary>Danh sách dấu hiệu hiện sau kết thúc "Bị bỏ lại" (GDD v3.4 §9.5): thấy rồi thì hiện tên, bỏ lỡ thì hiện "???".</summary>
    public static class MissedSigns
    {
        public static readonly FlagId SignalSeen = new FlagId("Signal_Seen");

        static readonly (FlagId flag, string text)[] Signs =
        {
            (SignalSeen, "Tín hiệu 43 % dù \"còn 7 ngày\""),
            (StoryFlags.GuestBook, "Sổ khách thư viện: hai người lạ, bốn ngày trước"),
            (StoryFlags.Page1, "Trang 1 của nhật ký, kẹt sau kệ trong kho"),
            (StoryFlags.M05LogRead, "Nhật ký bảng điều khiển: HÀNH KHÁCH: 2"),
            (StoryFlags.WatchNoticed, "Vệt dầu tròn, chỗ đồng hồ từng nằm"),
            (StoryFlags.TruthKnown, "Rowan kể lại chuyện bốn ngày trước"),
        };

        public static List<string> Lines(WorldState w)
        {
            var list = new List<string>();
            foreach (var (flag, text) in Signs) list.Add(w.IsSet(flag) ? "• " + text : "• ???");
            return list;
        }
    }
}
