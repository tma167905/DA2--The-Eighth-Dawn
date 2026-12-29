using System.Collections.Generic;
using System.Text;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.UI.Greybox
{
    /// <summary>Vẽ túi đồ (danh sách bên trái, mô tả bên phải) và đồng hồ bốn thẻ. Vẽ trong màn ảo cao 720 của <see cref="GreyboxHud"/>.</summary>
    public sealed class BagWatchHud
    {
        static readonly Color Cream = new Color(1f, .95f, .83f), Gold = new Color(1f, .84f, .51f), Mint = new Color(.73f, .88f, .83f), Row = new Color(.13f, .30f, .31f), RowOn = new Color(.52f, .30f, .15f);
        const float W = 860f, H = 560f, ListRows = 8;

        GUIStyle _title, _text, _name, _note, _tab, _count;

        void Ensure()
        {
            if (_title != null) return;
            GUIStyle S(int size, TextAnchor a, Color c, bool bold, bool wrap) => new GUIStyle(GUI.skin.label) { fontSize = size, alignment = a, wordWrap = wrap, clipping = wrap ? TextClipping.Overflow : TextClipping.Clip, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, normal = { textColor = c } };
            _title = S(24, TextAnchor.MiddleLeft, Gold, true, false);
            _text = S(20, TextAnchor.UpperLeft, Cream, false, true);
            _name = S(19, TextAnchor.MiddleLeft, Cream, true, false);
            _note = S(18, TextAnchor.UpperLeft, Mint, false, true);
            _tab = S(19, TextAnchor.MiddleCenter, Cream, true, false);
            _count = S(20, TextAnchor.MiddleRight, Gold, true, false);
        }

        static void Area(MenuButtons b, Rect r, float k, int id) => b.Add(new Rect(r.x * k, r.y * k, r.width * k, r.height * k), id);

        static Rect Panel(float sw, float sh)
        {
            var r = new Rect((sw - W) * .5f, Mathf.Max(6f, (sh - H) * .5f), W, H);
            GreyboxHud.Slice(r, "Panel_Dark", 48f, .6f);
            return r;
        }

        // ---------- túi đồ ----------

        public void DrawBag(ServiceRegistry s, BagWatchState bw, float sw, float sh, float k)
        {
            Ensure();
            bw.Buttons.Clear();
            var r = Panel(sw, sh);
            GUI.Label(new Rect(r.x + 34f, r.y + 22f, 200f, 36f), "TÚI ĐỒ", _title);
            if (bw.Rows.Count == 0) { GUI.Label(new Rect(r.x + 34f, r.y + 80f, 500f, 32f), "Túi đồ đang trống.", _text); return; }

            s.TryGet(out DefinitionRegistry<ItemDefinition> defs); s.TryGet(out Inventory inv); s.TryGet(out MachineState machine); s.TryGet(out WorldState world);
            int first = Mathf.Clamp(bw.Selected - (int)ListRows + 1, 0, Mathf.Max(0, bw.Rows.Count - (int)ListRows));
            for (int i = first; i < bw.Rows.Count && i < first + ListRows; i++)
            {
                var row = bw.Rows[i];
                var card = new Rect(r.x + 28f, r.y + 72f + (i - first) * 55f, 400f, 50f);
                GreyboxHud.Paint(card, i == bw.Selected ? RowOn : Row);
                Area(bw.Buttons, card, k, i);
                var icon = new Rect(card.x + 4f, card.y + 3f, 44f, 44f);
                if (row.Document != null && !row.Document.IsBook && row.Document.Background != null) GUI.DrawTexture(icon, row.Document.Background, ScaleMode.ScaleToFit);
                else GreyboxHud.Icon(icon, row.Document != null ? BookIcon(row.Document) : HybridArt.IdOf(row.Stack.Item.Value, row.Stack.Variant));
                GUI.Label(new Rect(card.x + 56f, card.y, 280f, 50f), Name(row, defs), _name);
                if (row.Document == null) GUI.Label(new Rect(card.xMax - 70f, card.y, 60f, 50f), "×" + row.Stack.Amount, _count);
            }
            if (first > 0) GUI.Label(new Rect(r.x + 400f, r.y + 52f, 30f, 20f), "▲", _note);
            if (first + ListRows < bw.Rows.Count) GUI.Label(new Rect(r.x + 400f, r.y + 512f, 30f, 24f), "▼", _note);

            var pick = bw.Rows[Mathf.Clamp(bw.Selected, 0, bw.Rows.Count - 1)];
            float x = r.x + 452f, w = W - 452f - 34f, y = r.y + 78f;
            var head = new GUIStyle(_title) { wordWrap = true, fontSize = 22, alignment = TextAnchor.UpperLeft };
            string name = Name(pick, defs);
            if (pick.Document != null)
            {
                y = Line(name, head, x, y, w) + 10f;
                y = Line(!string.IsNullOrEmpty(pick.Document.BagNote) ? pick.Document.BagNote : pick.Document.IsBook ? "Nhật ký nhặt được ở căn cứ, nét chữ giống hệt của mình. Mấy trang cuối bị rách mất."
                    : "Một trang bị xé khỏi nhật ký, nét chữ giống hệt của mình.", _text, x, y, w);
                return;
            }
            GreyboxHud.Icon(new Rect(x + (w - 150f) * .5f, y, 150f, 150f), HybridArt.IdOf(pick.Stack.Item.Value, pick.Stack.Variant));
            y = Line(name, head, x, y + 160f, w) + 8f;
            if (defs == null || !defs.TryGet(pick.Stack.Item.Value, out var def)) return;
            if (!string.IsNullOrEmpty(def.Description)) y = Line(def.Description, _text, x, y, w) + 10f;
            int reserved = inv != null ? inv.Reserved(pick.Stack.Item, pick.Stack.Variant) : 0;
            if (reserved > 0) y = Line("Đang giữ chỗ cho máy: " + reserved, _note, x, y, w) + 6f;
            var uses = new List<string>();
            foreach (var id in def.RelatedTasks) uses.Add(TaskTitle(machine, id));
            if (uses.Count > 0) Line("Dùng cho: " + string.Join(", ", uses) + ".", _note, x, y, w);
        }

        /// <summary>Sách hướng dẫn có hình riêng theo mã; nhật ký dùng hình sách chung.</summary>
        static string BookIcon(DocumentDefinition d) => HybridArt.Get(d.Id) != null ? d.Id : "BOOK01";

        static string TaskTitle(MachineState machine, string id)
        {
            if (machine != null) foreach (var t in machine.Tasks) if (t.id == id) return t.title.Substring(0, 1).ToLowerInvariant() + t.title.Substring(1);
            return id;
        }

        static string Name(BagRow row, DefinitionRegistry<ItemDefinition> defs)
        {
            if (row.Document != null) return char.ToUpper(row.Document.Title[0]) + row.Document.Title.Substring(1);
            string id = row.Stack.Item.Value, v = row.Stack.Variant, name = defs != null && defs.TryGet(id, out var d) ? d.DisplayName : id;
            if (string.IsNullOrEmpty(v)) return name;
            if (id == "MAT04") return name + " (mẫu " + v + ")";
            bool fine = v.EndsWith(CraftQuality.Fine);
            string rest = fine ? v.Substring(0, v.Length - CraftQuality.Fine.Length) : v;
            return name + (rest.Length > 0 ? " [" + rest + "]" : "") + (fine ? " (kỹ)" : "");
        }

        static float Line(string text, GUIStyle style, float x, float y, float w)
        {
            var c = new GUIContent(text);
            float h = style.CalcHeight(c, w);
            GUI.Label(new Rect(x, y, w, h + 4f), c, style);
            return y + h;
        }

        // ---------- đồng hồ ----------

        public void DrawWatch(ServiceRegistry s, BagWatchState bw, TimeManager time, float sw, float sh, float k)
        {
            Ensure();
            bw.Buttons.Clear();
            var r = Panel(sw, sh);
            const float gap = 8f;
            float tw = (W - 56f - gap * 3f) / 4f;
            for (int i = 0; i < BagWatchState.TabNames.Length; i++)
            {
                var tab = new Rect(r.x + 28f + i * (tw + gap), r.y + 26f, tw, 44f);
                GreyboxHud.Paint(tab, i == (int)bw.Tab ? RowOn : Row);
                GUI.Label(tab, (i + 1) + "  " + BagWatchState.TabNames[i], _tab);
                Area(bw.Buttons, tab, k, i);
            }
            var body = new Rect(r.x + 40f, r.y + 90f, W - 80f, H - 150f);
            s.TryGet(out WorldState world);
            switch (bw.Tab)
            {
                case WatchTab.Map: Map(s, world, body); break;
                case WatchTab.Journal: Journal(s, world, body); break;
                case WatchTab.Machine: Machine(s, world, body); break;
                default: Signal(time, world, body); break;
            }
        }

        void Map(ServiceRegistry s, WorldState world, Rect b)
        {
            float half = b.width * .5f - 14f, y = b.y;
            if (s.TryGet(out IAreaService areas) && world != null)
            {
                string here = areas.Current.Value;
                foreach (var a in areas.Areas) if (a != null && a.AreaId.Value == here) here = a.DisplayName;
                y = Line("Đang ở", _title, b.x, y, half) + 2f;
                y = Line(here, _text, b.x, y, half) + 16f;
                y = Line("Cổng dịch chuyển", _title, b.x, y, half) + 2f;
                foreach (var a in areas.Areas)
                    if (a != null) y = Line("•  " + a.DisplayName + ": " + (PortalRules.IsDestinationOpen(a, world, out _) ? "đã mở" : "còn khóa"), _text, b.x, y, half) + 2f;
            }
            float x = b.x + half + 28f; y = b.y;
            y = Line("Kết quả quét", _title, x, y, half) + 4f;
            if (!s.TryGet(out ScanLog log) || log.Entries.Count == 0) { Line("Chưa quét gì.", _text, x, y, half); return; }
            // Mới nhất ở trên; hết chỗ thì dừng, không cắt ngang chữ.
            for (int i = log.Entries.Count - 1; i >= 0; i--)
            {
                string text = "•  " + log.Entries[i].Text;
                if (y + _text.CalcHeight(new GUIContent(text), half) > b.yMax) break;
                y = Line(text, _text, x, y, half) + 2f;
            }
        }

        static readonly (string id, string title)[] Books =
        {
            ("BOOK01", "Sổ tay vật liệu và cơ khí"), ("BOOK02", "Sổ tay bảng điều khiển"), ("BOOK03", "Sách về đá năng lượng của Rowan"),
        };

        void Journal(ServiceRegistry s, WorldState world, Rect b)
        {
            if (world == null || !s.TryGet(out KnowledgeState know)) return;
            s.TryGet(out Inventory inv);
            var g = DailyGoals.Compute(world, know, inv);
            float y = Line("Mục tiêu", _title, b.x, b.y, b.width) + 4f;
            if (InspectRules.IsActive(world)) y = Line("•  " + InspectRules.Label(world), _text, b.x, y, b.width) + 4f;
            else foreach (var goal in GoalLog.Numbered(world, DailyGoals.Open(world, know, inv))) y = Line("•  " + goal.Label, _text, b.x, y, b.width) + 4f;
            if (!string.IsNullOrEmpty(g.Optional)) y = Line("•  Tùy chọn: " + g.Optional, _text, b.x, y, b.width) + 4f;
            if (!string.IsNullOrEmpty(g.Curious)) y = Line("•  Tò mò: " + g.Curious, _text, b.x, y, b.width) + 4f;
            y = Line("Sách đã đọc", _title, b.x, y + 16f, b.width) + 4f;
            bool any = false;
            foreach (var (id, title) in Books) if (know.HasBook(new BookId(id))) { any = true; y = Line("•  " + title, _text, b.x, y, b.width) + 2f; }
            if (!any) Line("Chưa đọc cuốn nào.", _text, b.x, y, b.width);
        }

        void Machine(ServiceRegistry s, WorldState world, Rect b)
        {
            if (!s.TryGet(out MachineState machine)) return;
            float y = Line($"Tiến độ sửa chữa: T = {machine.ProgressPercent():0.00} %", _title, b.x, b.y, b.width) + 8f;
            Bar(new Rect(b.x, y, b.width, 14f), (float)machine.ProgressPercent() / 100f, new Color(.51f, .87f, .79f));
            y += 30f;
            foreach (var module in new[] { "M01", "M02", "M03", "M04", "M05", "M06" })
            {
                int done = 0, all = 0;
                foreach (var t in machine.Tasks) if (t.module == module) { all++; if (machine.IsCompleted(t.id)) done++; }
                if (all == 0) continue;
                GUI.Label(new Rect(b.x, y, 340f, 32f), MachineParts.Name(module), _name);
                GUI.Label(new Rect(b.x + 350f, y, 300f, 32f), done == all ? "đang chạy tốt" : $"xong {done}/{all} việc", _name);
                y += 33f;
            }
            if (world != null && world.IsSet(StoryFlags.R20Done) && s.TryGet(out StoryCatalog story))
            {
                y = Line("Nhật ký máy", _title, b.x, y + 10f, b.width) + 2f;
                Line(story.Line(StoryIds.MachineLog), _text, b.x, y, b.width);
            }
        }

        void Signal(TimeManager time, WorldState world, Rect b)
        {
            if (time == null) return;
            bool truth = world != null && world.IsSet(StoryFlags.TruthKnown);
            float y = Line($"Ngày {time.Day} · {SignalRules.DaysLeft(time.Day, TimeManager.TotalDays, truth)}", _title, b.x, b.y, b.width) + 24f;
            int percent = SignalRules.SignalPercent(time);
            y = Line("Tín hiệu về nhà", _text, b.x, y, b.width) + 6f;
            Bar(new Rect(b.x, y, b.width - 110f, 24f), percent / 100f, percent > 30 ? new Color(.51f, .87f, .79f) : new Color(.95f, .55f, .30f));
            GUI.Label(new Rect(b.xMax - 100f, y - 6f, 100f, 36f), percent + " %", _count);
            Line("Số đo do đồng hồ tự ghi, không chỉnh tay được.", _note, b.x, y + 44f, b.width);
        }

        static void Bar(Rect r, float fill, Color color)
        {
            GreyboxHud.Paint(r, new Color(.05f, .13f, .15f));
            GreyboxHud.Paint(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fill), r.height), color);
        }
    }
}
