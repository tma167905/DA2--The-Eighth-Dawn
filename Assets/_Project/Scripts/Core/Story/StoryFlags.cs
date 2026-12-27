using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>Cờ cốt truyện trong <see cref="WorldState"/> (GDD v3.4 §9, §10.1). Là cờ nên tự lưu cùng save hiện có.</summary>
    public static class StoryFlags
    {
        public static readonly FlagId DiaryRead = new FlagId("DiaryRead");
        public static readonly FlagId Page1 = new FlagId("Page1");
        public static readonly FlagId Page2 = new FlagId("Page2");
        public static readonly FlagId GuestBook = new FlagId("GuestBook");
        public static readonly FlagId M05LogRead = new FlagId("M05LogRead");
        /// <summary>Đã có bằng chứng và từ ngày thứ hai: Rowan mở câu hỏi dẫn tới sự thật.</summary>
        public static readonly FlagId HasEvidence = new FlagId("HasEvidence");
        /// <summary>Đã sang ngày thứ hai: Rowan hỏi về người bạn đi cùng.</summary>
        public static readonly FlagId DayTwo = new FlagId("DayTwo");
        /// <summary>Đã sang ngày thứ ba (ngày cuối thật): câu của Rowan đổi thành "Đêm nay là đêm thứ bảy".</summary>
        public static readonly FlagId DayThree = new FlagId("DayThree");
        public static readonly FlagId TruthKnown = new FlagId("TruthKnown");
        /// <summary>Đã qua đối chất với Nolan.</summary>
        public static readonly FlagId TrapDone = new FlagId("TrapDone");

        public static readonly FlagId WatchSpilled = new FlagId("Watch_Spilled");
        public static readonly FlagId WatchOnTable = new FlagId("Watch_OnTable");
        public static readonly FlagId WatchNolanHas = new FlagId("Watch_NolanHas");
        public static readonly FlagId WatchInSlot = new FlagId("Watch_InSlot");
        /// <summary>Casper đã nhận ra đồng hồ không còn: mở câu hỏi với Nolan.</summary>
        public static readonly FlagId WatchNoticed = new FlagId("Watch_Noticed");
        /// <summary>Cờ tạm do hội thoại bật; <see cref="StoryBinder"/> trả đồng hồ rồi gỡ ngay.</summary>
        public static readonly FlagId WatchAskedBack = new FlagId("Watch_AskedBack");
        /// <summary>Nolan đã bảo Casper rời đi khi đồng hồ còn trong khe.</summary>
        public static readonly FlagId SlotBaited = new FlagId("Slot_Baited");

        /// <summary>Đang ở chế độ "Thử sửa chữa": không ghi bản lưu, không có đoạn truyện xen ngang. Không bao giờ nằm trong bản lưu.</summary>
        public static readonly FlagId Practice = new FlagId("RepairPractice");

        public static readonly FlagId R04Done = new FlagId("R04Completed");
        public static readonly FlagId R20Done = new FlagId("R20Completed");
    }
}
