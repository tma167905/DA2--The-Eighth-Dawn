using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>Dựng dữ liệu hội thoại Rowan, Felix, Nolan từ GDD v3.4 chương 8.</summary>
    internal static class DialogueDataBuilder
    {
        const string Folder = "Assets/_Project/Data/Dialogue";

        static DialogueChoice C(string text, string next, string[] require = null, string[] hide = null)
            => new DialogueChoice { text = text, next = next, requireFlags = require, hideIfFlags = hide };

        static DialogueNode N(string id, string parent, string text, DialogueChoice[] choices = null, string[] clues = null, string[] flags = null, bool menu = false, bool exit = false)
            => new DialogueNode { id = id, parent = parent, text = text, choices = choices, unlockClues = clues, setFlags = flags, isMenu = menu, isExit = exit };

        public static DialogueDefinition EnsureRowan()
        {
            System.IO.Directory.CreateDirectory(Folder);
            string path = Folder + "/Dialogue_NPC01_Rowan.asset";
            var d = AssetDatabase.LoadAssetAtPath<DialogueDefinition>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<DialogueDefinition>(); AssetDatabase.CreateAsset(d, path); }

            var topics = new[]
            {
                C("Tôi tìm sách về cơ khí.", "t_books"),
                C("Kim loại tốt tìm ở đâu?", "t_metal"),
                C("Có tài liệu về bảng điều khiển không?", "t_panel", hide: new[] { "Book_BOOK02" }),
                C("Có cuốn nào nói về đá phát sáng không?", "t_stone", hide: new[] { "Book_BOOK03" }),
                C("Sao anh nhìn tôi lạ vậy?", "t_friend", require: new[] { StoryFlags.DayTwo.Value }, hide: new[] { StoryFlags.TruthKnown.Value }),
                C("Anh biết gì về tôi và Nolan?", "t_truth", require: new[] { StoryFlags.HasEvidence.Value }, hide: new[] { StoryFlags.TruthKnown.Value }),
            };

            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Rowan: Trông cậu đỡ hơn hôm trước nhiều.\nCasper: Hôm trước?\nRowan: …À. Chắc tôi nhầm người. Tôi là Rowan, trông thư viện này.", topics, menu: true),
                N("menu", "", "Rowan: Cậu cần gì cứ hỏi nhé.", topics, menu: true),

                N("t_books", "menu", "Rowan: Sổ tay cơ khí ở giá B2. Tiện thì ký tên vào sổ khách nhé.", clues: new[] { "CL02" }, flags: new[] { "Q04_Accepted" }),
                N("t_metal", "menu", "Rowan: Bãi phế liệu cạnh xưởng Felix còn nhiều kết cấu cũ.", new[] { C("Nhận biết thế nào?", "t_metal2") }),
                N("t_metal2", "t_metal", "Rowan: Đừng tin màu sáng. Xem nó chịu được bao nhiêu lực đã.", clues: new[] { "CL01" }),
                N("t_panel", "menu", "Rowan: Quyển đó Felix mượn rồi để ở kho sau xưởng. Cứ vào lấy, kho sạch lắm."),
                N("t_stone", "menu", "Rowan: Cuốn này người làng tôi viết.\n(Rowan đưa sách, rồi nhìn Casper hồi lâu.)\nRowan: Cậu… cậu thật sự không nhớ nó sao?", flags: new[] { "Book_BOOK03" }),
                N("t_friend", "menu", "Rowan: Cậu bạn đi cùng cậu đâu rồi?\nCasper: Nolan? Anh ấy mới gặp tôi hôm qua mà.\n(Rowan im lặng.)"),

                // GDD v3.4 §8.1: có ít nhất một bằng chứng, từ ngày thứ hai.
                N("t_truth", "menu", "Rowan: Cậu tìm ra rồi. Hai cậu cùng tới đây, bốn ngày trước lúc cậu tỉnh. Nolan bảo cậu bị thương ở đầu, nhắc chuyện cũ sẽ nguy hiểm cho cậu. Tôi đã tin.\nTờ này cậu ta đánh rơi trước cửa kho đêm qua.",
                    new[] { C("Còn bao lâu nữa?", "t_truth3", require: new[] { StoryFlags.DayThree.Value }), C("Còn bao lâu nữa?", "t_truth2", hide: new[] { StoryFlags.DayThree.Value }) }, flags: new[] { StoryFlags.Page2.Value, StoryFlags.TruthKnown.Value }),
                // §8.1 "Ngay sau đó": HUD sửa số ngày theo cờ TruthKnown.
                N("t_truth2", "t_truth", "Rowan: Cậu không còn bốn, năm ngày đâu. Mai là ngày thứ bảy."),
                N("t_truth3", "t_truth", "Rowan: Cậu không còn bốn, năm ngày đâu. Đêm nay là đêm thứ bảy."),

                N("bye", "", "Rowan: Đi cẩn thận nhé.", exit: true),
            };

            d.EditorSet("DLG_NPC01", "NPC01", "Rowan", "Met_NPC01", "intro", nodes.ToArray());
            AssetDatabase.SaveAssets();
            return d;
        }

        /// <summary>Felix, thợ cơ khí (GDD v3.4 §8.2). Cờ Gift_* do GiftBinder đổi thành vật phẩm, mỗi món một lần.</summary>
        public static DialogueDefinition EnsureFelix()
        {
            System.IO.Directory.CreateDirectory(Folder);
            string path = Folder + "/Dialogue_NPC02_Felix.asset";
            var d = AssetDatabase.LoadAssetAtPath<DialogueDefinition>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<DialogueDefinition>(); AssetDatabase.CreateAsset(d, path); }

            var topics = new[]
            {
                C("Tôi cần hai công tắc cho bảng điều khiển.", "t_switch", hide: new[] { VillageFlags.Q02Done.Value }),
                C("Anh có tấm hợp kim nào không?", "t_alloy", hide: new[] { VillageFlags.Q01Done.Value }),
                C("Tôi cần dầu bôi trơn.", "t_oil", hide: new[] { GiftFlags.Oil.Value, GiftFlags.HasTwoFruits.Value }),
                C("Đổi hai quả phát sáng lấy lọ dầu nhé.", "t_trade", require: new[] { GiftFlags.HasTwoFruits.Value }, hide: new[] { GiftFlags.Oil.Value }),
                C("Nghe nói sàn kho của anh mục hết rồi?", "t_shed"),
            };
            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Felix: Lại bánh răng hả? Cái hôm nọ hỏng rồi à?\nCasper: Hôm nọ nào?\nFelix: Ơ… ờ, chắc tôi lẫn. Tôi là Felix, thợ máy ở đây.", topics, menu: true),
                N("menu", "", "Felix: Cần gì nào?", topics, menu: true),
                // Q02 (§3.3): sửa hộp điều khiển trên bàn trước xưởng.
                N("t_switch", "menu", "Felix: Có đấy. Nhưng hộp điều khiển trên bàn kia hỏng mấy hôm rồi. Sửa giúp tôi đi, rồi công tắc với hợp chất liên kết là của cậu."),
                // Q01 (§3.3, §8.2): Felix gợi ý nhầm tấm sáng bóng; số đo mới đúng.
                N("t_alloy", "menu", "Felix: Trên bàn mẫu có ba tấm. Lấy tấm sáng bóng nhất ấy, chắc chắn là cứng nhất! Cần thêm thì ra bãi phế liệu cạnh xưởng mà tìm."),
                N("t_oil", "menu", "Felix: Hai quả phát sáng đổi một lọ dầu. Ngoài ngoại ô có đấy, tối chúng mới nở."),
                N("t_trade", "menu", "Felix: Đúng hai quả. Dầu của cậu đây.", flags: new[] { GiftFlags.Oil.Value }),
                N("t_shed", "menu", "Felix: Sàn mục? Tôi mới thay sàn tháng trước mà. Ai bảo cậu thế?"),
                N("bye", "", "Felix: Có gì hỏng cứ mang qua.", exit: true),
            };
            d.EditorSet("DLG_NPC02", "NPC02", "Felix", "Met_NPC02", "intro", nodes.ToArray());
            AssetDatabase.SaveAssets();
            return d;
        }

        /// <summary>Nolan ở căn cứ (GDD v3.4 §8.3, §9.1). Câu hỏi về đồng hồ chỉ hiện sau khi người chơi tự nhận ra là nó đã mất.</summary>
        public static DialogueDefinition EnsureNolan()
        {
            System.IO.Directory.CreateDirectory(Folder);
            string path = Folder + "/Dialogue_NPC04_Nolan.asset";
            var d = AssetDatabase.LoadAssetAtPath<DialogueDefinition>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<DialogueDefinition>(); AssetDatabase.CreateAsset(d, path); }

            var topics = new[]
            {
                C("Cậu có thấy đồng hồ của mình đâu không?", "t_watch", require: new[] { StoryFlags.WatchNolanHas.Value, StoryFlags.WatchNoticed.Value }),
                C("Sao cậu lại giúp mình?", "t_why"),
                C("Cỗ máy này hỏng nặng không?", "t_machine"),
                C("Kho sau xưởng có gì vậy?", "t_shed"),
                C("Cậu vào kho lấy giúp mình con chip được không?", "t_fetch", hide: new[] { VillageFlags.ShedChipPicked.Value, VillageFlags.NolanFetchedChip.Value }),
                C("Tối qua cậu đi đâu thế?", "t_night", require: new[] { StoryFlags.DayTwo.Value }, hide: new[] { StoryFlags.R04Done.Value }),
            };
            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Nolan: Tôi là Nolan, đi khảo sát quanh đây thôi. Thấy có ánh sáng lạ nên tôi chạy tới. Máy móc thì tôi cũng biết chút ít, để tôi giúp cậu một tay!", topics, menu: true),
                N("menu", "", "Nolan: Cần gì cứ gọi tôi.", topics, menu: true),
                N("t_why", "menu", "Nolan: Ai bỏ mặc người gặp nạn được chứ. Cậu cũng sẽ làm thế cho tôi mà."),
                N("t_machine", "menu", "Nolan: Cậu may đấy, ba phần này còn nguyên. Chỉ còn cụm bánh răng, lõi năng lượng với bảng điều khiển thôi."),
                N("t_shed", "menu", "Nolan: Sàn trong đó mục hết rồi. Cần chip thì để tôi vào lấy cho."),
                // §3.3 bậc 4: nhờ Nolan thì nhận chip và BOOK02, nhưng không vào kho nên dễ bỏ lỡ Trang 1.
                N("t_fetch", "menu", "Nolan: Để tôi. Cậu đứng đây nhé.\n(Một lúc sau anh ta quay lại, tay cầm con chip và một cuốn sổ tay.)\nNolan: Cầm lấy. Trong đó chẳng có gì đâu.", flags: new[] { VillageFlags.NolanFetchedChip.Value }),
                N("t_night", "menu", "Nolan: Tôi đi khảo sát thôi."),
                N("t_watch", "menu", "Nolan: À, mình thấy cậu để đó nên cầm đi lau giúp cậu luôn.", new[] { C("Cho mình xin lại.", "t_watch_back"), C("Cảm ơn, giữ giúp mình nhé.", "t_watch_keep") }),
                N("t_watch_back", "menu", "Nolan: Đây, sạch bong nhé.", flags: new[] { StoryFlags.WatchAskedBack.Value }),
                N("t_watch_keep", "menu", "Nolan: Cứ để đó cho mình."),
                N("bye", "", "Nolan: Ừ, đi đi. Tôi trông máy cho.", exit: true),
            };
            d.EditorSet("DLG_NPC04", "NPC04", "Nolan", "Met_NPC04_Base", "intro", nodes.ToArray());
            AssetDatabase.SaveAssets();
            return d;
        }
    }
}
