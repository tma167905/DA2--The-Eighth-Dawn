using System.Collections.Generic;
using System.Text.RegularExpressions;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>
    /// Dòng hướng dẫn phím chỉ hiện trong lần mở đầu tiên của mỗi màn. Đã thấy thì ghi cờ "Hint_…" vào tiến trình,
    /// nên nạp lại ván không hiện lại, chơi mới thì hiện lại.
    /// </summary>
    public static class FirstTimeHints
    {
        sealed class Opening { public int Frame = -10; public bool Show; public string Page; }
        static readonly Dictionary<string, Opening> _open = new Dictionary<string, Opening>();

        public static FlagId Flag(string id) => new FlagId("Hint_" + id);

        static WorldState World => GameContext.Services != null && GameContext.Services.TryGet(out WorldState w) ? w : null;

        /// <summary>
        /// Gọi mỗi khung hình khi vẽ màn <paramref name="id"/>. true suốt lần mở đầu tiên, false ở các lần sau.
        /// Có <paramref name="page"/> thì chỉ hiện ở trang đầu tiên của lần đó.
        /// </summary>
        public static bool Show(string id, string page = null)
        {
            if (!_open.TryGetValue(id, out var o)) _open[id] = o = new Opening();
            if (Time.frameCount - o.Frame > 2 || o.Frame > Time.frameCount)
            {
                var world = World;
                o.Show = world == null || !world.IsSet(Flag(id));
                o.Page = page;
                if (o.Show) world?.Set(Flag(id));
            }
            o.Frame = Time.frameCount;
            if (page != o.Page) o.Show = false;
            return o.Show;
        }
    }

    /// <summary>
    /// Mũi tên chỉ đường chỉ dẫn ba loại đích: ba bộ phận cần kiểm tra lúc đầu, lần đầu gặp mỗi nhân vật và lần đầu dịch chuyển. Tới nơi thì
    /// ghi cờ "Guided_…" vào tiến trình, từ đó không dẫn nữa. Các đích khác (máy, bàn, sách, đồ nhặt…) chỉ có dòng chữ nhiệm vụ.
    /// </summary>
    public static class FirstTimeGuide
    {
        public const string Portal = "portal";
        const string Npc = "npc:", Check = "check:";

        public static FlagId Flag(string target) => new FlagId("Guided_" + target);

        /// <summary>Đã xong việc cần làm ở đích: xem xong bộ phận, nói chuyện với nhân vật, hay dùng cổng.</summary>
        public static bool Finished(WorldState w, string target)
        {
            if (target == Portal) return w.IsSet(FirstTimeHints.Flag("use_PortalInteractable"));
            if (target.StartsWith(Check, System.StringComparison.Ordinal)) return !InspectRules.NeedsLook(w, target.Substring(Check.Length));
            return target.StartsWith(Npc, System.StringComparison.Ordinal) && w.IsSet(new FlagId("Met_" + target.Substring(Npc.Length)));
        }

        /// <summary>Có dẫn tới đích này không.</summary>
        public static bool Leads(WorldState w, string target)
            => (target == Portal || target.StartsWith(Check, System.StringComparison.Ordinal) || target.StartsWith(Npc, System.StringComparison.Ordinal))
                && !w.IsSet(Flag(target)) && !Finished(w, target);

        /// <summary>Đích cần dẫn tới lúc này khi đứng ở khu <paramref name="here"/>; rỗng nếu không cần dẫn.</summary>
        public static string Next(WorldState w, List<DailyGoals.Goal> open, string here)
        {
            if (InspectRules.IsActive(w))
            {
                if (here == DailyGoals.Base)
                    foreach (var m in InspectRules.Modules) if (Leads(w, Check + m)) return Check + m;
                return string.Empty;
            }
            foreach (var g in open)
            {
                bool elsewhere = g.Area != here;
                if (elsewhere && !w.IsSet(new FlagId("R05Completed"))) continue;   // nhiệm vụ 1 ở ngay căn cứ: chưa giục đi xa
                string target = elsewhere ? Portal : g.Target;
                if (Leads(w, target)) return target;
            }
            return string.Empty;
        }
    }

    /// <summary>Chữ cho người chơi: lời nhắc phím E và tên thay cho mã nội bộ (R05, CRA02, BOOK01…).</summary>
    public static class PlayerText
    {
        const string Key = "E — ";
        static readonly Regex Code = new Regex(@"\b(?:R\d\d|BOOK\d\d|(?:MAT|CRA|COM|CON|TOOL|AUX)\d\d)\b", RegexOptions.Compiled);

        public static string LowerFirst(string s) => string.IsNullOrEmpty(s) ? s : char.ToLower(s[0]) + s.Substring(1);

        /// <summary>"E — Đọc nhật ký" → "Bấm phím E để đọc nhật ký" (lần đầu) hoặc "Đọc nhật ký".</summary>
        public static string Prompt(string raw, bool withKey)
        {
            if (string.IsNullOrEmpty(raw) || !raw.StartsWith(Key)) return raw;
            string action = raw.Substring(Key.Length);
            return withKey ? "Bấm phím E để " + LowerFirst(action) : action;
        }

        /// <summary>Thay mã nội bộ bằng tên người chơi hiểu được; không biết tên thì giữ nguyên.</summary>
        public static string Names(string text)
        {
            if (string.IsNullOrEmpty(text) || GameContext.Services == null) return text;
            return Code.Replace(text, m => NameOf(m.Value));
        }

        static string NameOf(string id)
        {
            var s = GameContext.Services;
            if (id == "BOOK01") return "sổ tay cơ khí";
            if (id == "BOOK02") return "sổ tay bảng điều khiển";
            if (id == "BOOK03") return "sách về đá năng lượng";
            if (id[0] == 'R' && s.TryGet(out MachineState machine)) return machine.TaskName(id);
            if (s.TryGet(out DefinitionRegistry<ItemDefinition> items) && items.TryGet(id, out var def)) return LowerFirst(def.DisplayName);
            return id;
        }
    }
}
