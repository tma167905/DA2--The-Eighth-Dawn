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
                C("Anh biết gì về tôi?", "t_truth", require: new[] { StoryFlags.HasEvidence.Value }, hide: new[] { StoryFlags.TruthKnown.Value }),
            };

            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Rowan: Cậu tới một mình à?\nCasper: Vâng.\nRowan: …Vậy à. Tôi là Rowan, trông thư viện này.", topics, menu: true),
                N("menu", "", "Rowan: Cậu cần gì cứ hỏi nhé.", topics, menu: true),

                N("t_books", "menu", "Rowan: Sổ tay cơ khí ở giá B2. Tiện thì ký tên vào sổ khách nhé.", clues: new[] { "CL02" }, flags: new[] { "Q04_Accepted" }),
                N("t_metal", "menu", "Rowan: Bãi phế liệu cạnh xưởng Felix còn nhiều kết cấu cũ.", new[] { C("Nhận biết thế nào?", "t_metal2") }),
                N("t_metal2", "t_metal", "Rowan: Đừng tin màu sáng. Đo độ cứng đã, rồi so với sổ tay cơ khí.", clues: new[] { "CL01" }),
                N("t_panel", "menu", "Rowan: Quyển đó Felix mượn rồi để ở kho sau xưởng. Cứ vào lấy."),
                N("t_stone", "menu", "Rowan: Cuốn này người làng tôi viết.\n(Rowan đưa sách, nhưng chưa buông tay ngay.)\nCasper: Có chuyện gì sao?\nRowan: …Không. Cậu cầm đi.", flags: new[] { "Book_BOOK03" }),
                N("t_friend", "menu", "Rowan: Tôi nhìn cậu à? Xin lỗi.\n(Anh ta gấp cuốn sổ khách lại, hơi vội.)\nRowan: Đầu cậu còn đau không?\nCasper: …Tôi đâu có kể là mình đau đầu."),

                // GDD v3.4 §8.1: có ít nhất một bằng chứng, từ ngày thứ hai.
                N("t_truth", "menu", "Rowan: Bốn ngày trước lúc cậu tỉnh, có hai người từ trên trời xuống. Một người là cậu.\nCasper: Còn người kia?\nRowan: …Sáng nào cậu chẳng chào cậu ta.",
                    new[] { C("…Nolan?", "t_truth_why") }, flags: new[] { StoryFlags.Page2.Value, StoryFlags.TruthKnown.Value }),
                N("t_truth_why", "menu", "Rowan: Cậu ta bảo cậu bị thương ở đầu, nhắc chuyện cũ sẽ nguy hiểm cho cậu. Tôi đã tin.\n(Rowan đặt một tờ giấy lên bàn.)\nRowan: Đêm qua cậu ta đánh rơi tờ này trước cửa kho. Chữ của cậu.",
                    new[] { C("Còn bao lâu nữa?", "t_truth3", require: new[] { StoryFlags.DayThree.Value }), C("Còn bao lâu nữa?", "t_truth2", hide: new[] { StoryFlags.DayThree.Value }) }),
                // §8.1 "Ngay sau đó": HUD sửa số ngày theo cờ TruthKnown.
                N("t_truth2", "t_truth_why", "Rowan: Cậu ở đây sáu ngày rồi, không phải hai.\nRowan: Mai là ngày thứ bảy."),
                N("t_truth3", "t_truth_why", "Rowan: Cậu ở đây bảy ngày rồi, không phải ba.\nRowan: Đêm nay là đêm thứ bảy."),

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
                C("Anh có tấm hợp kim nào không?", "t_alloy", hide: new[] { VillageFlags.Q01Done.Value, AlloyTrial.ShinyRuined.Value }),
                C("Tấm sáng bóng nứt đôi rồi.", "t_cracked", require: new[] { AlloyTrial.ShinyRuined.Value }, hide: new[] { VillageFlags.Q01Done.Value }),
                C("Tôi cần dầu bôi trơn.", "t_oil", hide: new[] { GiftFlags.Oil.Value, GiftFlags.HasTwoFruits.Value }),
                C("Đổi hai quả phát sáng lấy lọ dầu nhé.", "t_trade", require: new[] { GiftFlags.HasTwoFruits.Value }, hide: new[] { GiftFlags.Oil.Value }),
                C("Sàn kho của anh có chắc không?", "t_shed"),
            };
            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Felix: Bánh răng hả?\nCasper: Sao anh biết?\nFelix: Nhìn tay cậu kìa, dầu mỡ thế kia còn gì nữa. Tôi là Felix, thợ máy ở đây.", topics, menu: true),
                N("menu", "", "Felix: Cần gì nào?", topics, menu: true),
                // Q02 (§3.3): sửa hộp điều khiển trên bàn trước xưởng.
                N("t_switch", "menu", "Felix: Có đấy. Nhưng hộp điều khiển trên bàn kia hỏng mấy hôm rồi. Sửa giúp tôi đi, rồi công tắc với hợp chất liên kết là của cậu."),
                // Q01 (§3.3, §8.2): Felix gợi ý nhầm tấm sáng bóng; số đo mới đúng.
                N("t_alloy", "menu", "Felix: Trên bàn mẫu có ba tấm. Lấy tấm sáng bóng nhất ấy, chắc chắn là cứng nhất! Cần thêm thì ra bãi phế liệu cạnh xưởng mà tìm."),
                N("t_cracked", "menu", "Felix: …Ơ, cứng mà giòn thế này à? Hình như sổ tay ở thư viện có ghi đấy.\nFelix: Ra bàn mẫu đổi tấm khác đi."),
                N("t_oil", "menu", "Felix: Hai quả phát sáng đổi một lọ dầu. Ngoài ngoại ô có đấy, tối chúng mới nở."),
                N("t_trade", "menu", "Felix: Đúng hai quả. Dầu của cậu đây.", flags: new[] { GiftFlags.Oil.Value }),
                N("t_shed", "menu", "Felix: Chắc chứ, tôi mới thay tháng trước. Ai sợ thì cứ đứng ngoài, tôi không ép!"),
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
                C("Rowan ở thư viện là người thế nào?", "t_rowan", require: new[] { "Met_NPC01" }, hide: new[] { StoryFlags.TruthKnown.Value }),
                C("Tối qua cậu đi đâu thế?", "t_night", require: new[] { StoryFlags.DayTwo.Value }, hide: new[] { StoryFlags.R04Done.Value }),
            };
            var nodes = new List<DialogueNode>
            {
                N("intro", "", "Nolan: Tôi là Nolan, đi khảo sát quanh đây thôi. Thấy có ánh sáng lạ nên tôi chạy tới. Máy móc thì tôi cũng biết chút ít, để tôi giúp cậu một tay!", topics, menu: true),
                N("menu", "", "Nolan: Cần gì cứ gọi tôi.", topics, menu: true),
                N("t_why", "menu", "Nolan: Ai bỏ mặc người gặp nạn được chứ. Cậu cũng sẽ làm thế cho tôi mà."),
                N("t_machine", "menu", "Nolan: Cậu may đấy, ba phần này còn nguyên. Chỉ còn cụm bánh răng, lõi năng lượng với bảng điều khiển thôi."),
                N("t_shed", "menu", "Nolan: Đồ cũ của Felix thôi. Sàn kêu cót két, tôi đi còn thấy ghê. Cần chip thì để tôi vào lấy cho."),
                // §3.3 bậc 4: nhờ Nolan thì nhận chip và BOOK02, nhưng không vào kho nên dễ bỏ lỡ Trang 1.
                N("t_fetch", "menu", "Nolan: Để tôi. Cậu đứng đây nhé.\n(Một lúc sau anh ta quay lại, tay cầm con chip và một cuốn sổ tay.)\nNolan: Cầm lấy. Bụi mù mịt, may mà cậu không phải vào.", flags: new[] { VillageFlags.NolanFetchedChip.Value }),
                N("t_rowan", "menu", "Nolan: Tốt tính lắm. Chỉ là hay nhìn người lạ hơi lâu.\nCasper: Ừ, mình cũng thấy thế.\nNolan: Chắc ở một mình với sách lâu quá thôi. Cậu đừng để bụng."),
                N("t_night", "menu", "Nolan: Ra bãi đá đo mấy mẫu. Ban đêm chúng sáng đẹp lắm, hôm nào cậu đi xem thử."),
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
