using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Một câu thoại ngắn hoặc dòng tự nhủ, tra theo mã.</summary>
    [Serializable] public struct StoryLine { public string id; public string text; }

    /// <summary>Một trang trong hoạt cảnh chữ. Chữ {day}, {realDay} được thay bằng tên ngày lúc chạy.</summary>
    [Serializable]
    public struct StoryPage
    {
        public string heading;
        public string body;
        public Texture2D image;   // hình minh họa trên khung thoại (vd. bức ký họa); trang kết thúc không dùng
        public bool flipDay;      // kết thúc SE: tên ngày đang chơi lật thành ngày thật (số 3 lật thành 7, GDD v3.4 §9.5)
    }

    /// <summary>Chuỗi trang: đối chất hoặc một kết thúc.</summary>
    [Serializable] public struct StorySequence { public string id; public StoryPage[] pages; }

    /// <summary>Thẻ "+1 Tri thức" ứng với một kết thúc.</summary>
    [Serializable] public struct KnowledgeCard { public string endingId; public string title; public string body; }

    /// <summary>Mã câu thoại và chuỗi trang trong <see cref="StoryCatalog"/>.</summary>
    public static class StoryIds
    {
        public const string ConfrontKnown = "confront_known", ConfrontUnaware = "confront_unaware";

        public const string OilSpill = "oil_spill", OilWet = "oil_wet", OilMark = "oil_mark", WatchMissing = "watch_missing";
        public const string AfterR04 = "after_r04", BareWrist = "bare_wrist", GateForgot = "gate_forgot";
        public const string SlotEmpty = "slot_empty", SlotNumbers = "slot_numbers", SlotBait = "slot_bait", SlotCooling = "slot_cooling";
        public const string TruthWait = "truth_wait", MachineLog = "machine_log", LaunchAsk = "launch_ask", CardFooter = "card_footer";

        // Mở đầu (§6): chuỗi trước khi được điều khiển, và chuỗi ngắn sau khi đọc xong nhật ký.
        public const string Opening = "opening", AfterDiary = "after_diary", Invite = "invite", NolanIntro = "nolan_intro";
        // Câu ngắn của Nolan (§4.1, §8.3).
        public const string R19Note = "r19_note", ActOneCheer = "act1_cheer", M01On = "m01_on";
        public const string M05Flash = "m05_flash", ShedVisited = "shed_visited", Day3Hurry = "day3_hurry";
        // Hai nhiệm vụ ở xưởng Felix (§3.3, §8.2).
        public const string Q01Hint = "q01_hint", Q01Wrong = "q01_wrong", Q01Soft = "q01_soft", Q01Right = "q01_right";
        public const string Q01TakeShiny = "q01_take_shiny", Q01TakeSoft = "q01_take_soft", Q01Cracked = "q01_cracked", Q01Bent = "q01_bent";
        public const string Q02Hint = "q02_hint", Q02Done = "q02_done", MissedHeading = "missed_heading";
    }

    /// <summary>Toàn bộ chữ của cốt truyện đồng hồ và bốn kết thúc (GDD v3.4 chương 9). Dữ liệu thiết kế bất biến.</summary>
    [CreateAssetMenu(menuName = "SevenDays/Story Catalog", fileName = "StoryCatalog")]
    public sealed class StoryCatalog : ScriptableObject
    {
        [SerializeField] StoryLine[] lines = new StoryLine[0];
        [SerializeField] StorySequence[] sequences = new StorySequence[0];
        [SerializeField] KnowledgeCard[] cards = new KnowledgeCard[0];
        [SerializeField, Tooltip("Nhật ký đọc lại được từ túi đồ (GDD v3.4 §2.2).")] DocumentDefinition diary;
        [SerializeField] DocumentDefinition[] loosePages = new DocumentDefinition[0];
        [SerializeField, Tooltip("Ba cuốn sách hướng dẫn, mã trùng mã sách; có sách nào thì mở được trong túi đồ.")] DocumentDefinition[] guideBooks = new DocumentDefinition[0];

        public StorySequence[] Sequences => sequences ?? new StorySequence[0];
        public DocumentDefinition Diary => diary;
        /// <summary>Các trang bị xé: không nằm trong nhật ký, tìm được thì thành tờ rời trong túi đồ (hiện khi ReadFlag của tờ đó bật).</summary>
        public DocumentDefinition[] LoosePages => loosePages ?? new DocumentDefinition[0];
        /// <summary>Sách hướng dẫn BOOK01–03: Id của tài liệu là mã sách.</summary>
        public DocumentDefinition[] GuideBooks => guideBooks ?? new DocumentDefinition[0];
        public KnowledgeCard[] Cards => cards ?? new KnowledgeCard[0];

        /// <summary>Câu thoại theo mã; chuỗi rỗng nếu không có.</summary>
        public string Line(string id)
        {
            if (lines != null) foreach (var l in lines) if (l.id == id) return l.text ?? string.Empty;
            return string.Empty;
        }

        public bool TryGetSequence(string id, out StorySequence sequence)
        {
            foreach (var s in Sequences) if (s.id == id) { sequence = s; return true; }
            sequence = default; return false;
        }

        public bool TryGetCard(string endingId, out KnowledgeCard card)
        {
            foreach (var c in Cards) if (c.endingId == endingId) { card = c; return true; }
            card = default; return false;
        }

#if UNITY_EDITOR
        /// <summary>Chỉ dùng bởi builder trong Editor. Trang nào chưa có ảnh thì giữ ảnh đã gán bằng tay.</summary>
        public void EditorSetGuideBooks(params DocumentDefinition[] list) { guideBooks = list; UnityEditor.EditorUtility.SetDirty(this); }
        public void EditorSetLoosePages(params DocumentDefinition[] list) { loosePages = list; UnityEditor.EditorUtility.SetDirty(this); }

        public void EditorSet(StoryLine[] newLines, StorySequence[] newSequences, KnowledgeCard[] newCards)
        {
            for (int i = 0; i < newSequences.Length; i++)
            {
                if (!TryGetSequence(newSequences[i].id, out var old) || old.pages == null) continue;
                var pages = newSequences[i].pages;
                for (int p = 0; p < pages.Length && p < old.pages.Length; p++) if (pages[p].image == null) pages[p].image = old.pages[p].image;
            }
            lines = newLines; sequences = newSequences; cards = newCards;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
