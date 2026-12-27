using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.UI.Menu
{
    /// <summary>
    /// Vẽ menu chính, menu tạm dừng và trang cài đặt (IMGUI, màn ảo cao 720). Chỉ đọc trạng thái; vùng nút được ghi lại vào
    /// <see cref="MenuButtons"/> để lớp điều khiển biết chuột bấm trúng nút nào.
    /// </summary>
    public sealed class MenuHud
    {
        static readonly Color Ink = new Color(.29f, .16f, .09f), Cream = new Color(1f, .95f, .83f), Teal = new Color(.11f, .28f, .30f), Tan = new Color(.93f, .81f, .59f), Gold = new Color(.72f, .47f, .20f);

        static float K => Mathf.Max(0.75f, Screen.height / 720f);
        static float SW => Screen.width / K;
        static float SH => Screen.height / K;

        GUIStyle _title, _item, _text, _small, _light, _item2;

        void Ensure()
        {
            if (_title != null) return;
            GUIStyle S(int size, TextAnchor a, Color c, bool bold) => new GUIStyle(GUI.skin.label) { fontSize = size, alignment = a, wordWrap = true, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, normal = { textColor = c }, hover = { textColor = c } };   // không đặt hover thì rê chuột vào chữ hóa trắng
            _title = S(30, TextAnchor.MiddleCenter, Ink, true);
            _item = S(21, TextAnchor.MiddleCenter, Ink, true);
            _item2 = S(21, TextAnchor.MiddleCenter, Ink, true);   // tiêu đề cột: không đổi màu theo nút
            _text = S(20, TextAnchor.MiddleLeft, Ink, true);
            _small = S(18, TextAnchor.MiddleCenter, Ink, false);
            _light = S(18, TextAnchor.MiddleCenter, Cream, true);
        }

        // ---------- mảnh ghép ----------

        static void Round(Rect r, Color fill, Color line, float radius, float width = 1.5f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
            if (width > 0f) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, line, width, radius);
        }

        static void Area(MenuButtons buttons, Rect r, int id) => buttons.Add(new Rect(r.x * K, r.y * K, r.width * K, r.height * K), id);

        void Button(MenuButtons buttons, Rect r, string text, int id, bool selected, bool enabled = true)
        {
            Round(r, selected ? Teal : Tan, Gold, 11f);
            Color ink = selected ? Cream : Ink;
            if (!enabled) ink.a = .5f;
            _item.normal.textColor = _item.hover.textColor = ink;
            GUI.Label(r, text, _item);
            Area(buttons, r, id);
        }

        static void Dim(float alpha)
        {
            var old = GUI.color; GUI.color = new Color(.05f, .04f, .07f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, SW, SH), Texture2D.whiteTexture); GUI.color = old;
        }

        Rect Panel(float w, float h, string title)
        {
            var r = new Rect((SW - w) * .5f, Mathf.Max(8f, (SH - h) * .5f), w, h);
            Greybox.GreyboxHud.Slice(r, "Panel", 48f, .7f);
            GUI.Label(new Rect(r.x + 30f, r.y + 26f, w - 60f, 44f), title, _title);
            return r;
        }

        // ---------- màn ----------

        public void DrawPause(PauseMenuState p, SettingsState settings)
        {
            Ensure();
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(K, K, 1f));
            Dim(.55f);
            if (settings != null && settings.Visible) Settings(settings);
            else
            {
                p.Buttons.Clear();
                var r = Panel(520f, string.IsNullOrEmpty(p.Note) ? 310f : 370f, "Tạm dừng");
                for (int i = 0; i < PauseMenuState.Items.Length; i++)
                    Button(p.Buttons, new Rect(r.x + 60f, r.y + 84f + i * 58f, r.width - 120f, 48f), PauseMenuState.Items[i], i, i == p.Selected);
                if (!string.IsNullOrEmpty(p.Note)) GUI.Label(new Rect(r.x + 40f, r.y + 262f, r.width - 80f, 56f), p.Note, _small);
            }
            GUI.matrix = old;
        }

        public void DrawMain(MainMenuState m, SettingsState settings)
        {
            Ensure();
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(K, K, 1f));
            m.Buttons.Clear();
            var full = new Rect(0f, 0f, SW, SH);
            var back = HybridArt.Get("menu");
            if (back != null) GUI.DrawTexture(full, back, ScaleMode.ScaleAndCrop); else Dim(1f);

            if (settings != null && settings.Visible) { Dim(.35f); Settings(settings); }
            else if (m.PracticeOpen) { Dim(.35f); Practice(m); }
            else
            {
                var logo = HybridArt.Get("Logo");
                const float w = 400f, step = 56f;
                float top = Mathf.Max(12f, SH * .5f - 330f);
                if (logo != null) GUI.DrawTexture(new Rect((SW - 620f) * .5f, top, 620f, 220f), logo, ScaleMode.ScaleToFit);
                else GUI.Label(new Rect(0f, top + 60f, SW, 80f), "The Eighth Dawn", _title);
                float y = top + 236f;
                string[] items = { "Chơi mới", m.HasSave ? "Tiếp tục" : m.SaveDamaged ? "Tiếp tục (bản lưu bị hỏng)" : "Tiếp tục (chưa có bản lưu)", "Thử sửa chữa", "Cài đặt", "Thoát" };
                var box = new Rect((SW - w) * .5f - 26f, y - 18f, w + 52f, items.Length * step + 28f);
                Round(box, new Color(1f, .95f, .83f, .82f), Gold, 18f, 2f);
                for (int i = 0; i < items.Length; i++)
                    Button(m.Buttons, new Rect((SW - w) * .5f, y + i * step, w, 48f), items[i], i, !m.ConfirmingNew && i == m.Selected, i != 1 || m.HasSave);
                if (!string.IsNullOrEmpty(m.Note))
                {
                    var note = new Rect((SW - 620f) * .5f, box.yMax + 12f, 620f, 40f);
                    Round(note, new Color(.08f, .16f, .18f, .9f), Gold, 10f);
                    GUI.Label(note, m.Note, _light);
                }
                if (m.ConfirmingNew)
                {
                    m.Buttons.Clear();
                    Dim(.5f);
                    var r = Panel(560f, 330f, "Chơi mới?");
                    GUI.Label(new Rect(r.x + 50f, r.y + 80f, r.width - 100f, 80f), "Bản lưu hiện có sẽ bị xóa và không lấy lại được.", _small);
                    Button(m.Buttons, new Rect(r.x + 70f, r.y + 172f, r.width - 140f, 48f), "Xóa bản lưu, chơi mới", 0, m.Selected == 0);
                    Button(m.Buttons, new Rect(r.x + 70f, r.y + 230f, r.width - 140f, 48f), "Giữ bản lưu", 1, m.Selected == 1);
                }
            }
            GUI.matrix = old;
        }

        /// <summary>Mỗi bộ phận của cỗ máy một cột, mỗi việc một nút; việc đã thử xong có dấu tích.</summary>
        void Practice(MainMenuState m)
        {
            const float colW = 330f, gap = 22f, rowH = 62f;
            float w = Mathf.Min(SW - 24f, 3f * colW + 2f * gap + 80f), col = (w - 80f - 2f * gap) / 3f;
            var r = Panel(w, 520f, "Thử sửa chữa");
            GUI.Label(new Rect(r.x + 40f, r.y + 70f, w - 80f, 30f), string.IsNullOrEmpty(m.Note) ? "Chọn một việc để làm ngay. Đủ vật liệu, không ảnh hưởng bản lưu." : m.Note, _small);
            string module = null; int c = -1, row = 0;
            for (int i = 0; i < m.Practice.Count; i++)
            {
                var p = m.Practice[i];
                if (p.Module != module)
                {
                    module = p.Module; c++; row = 0;
                    GUI.Label(new Rect(r.x + 40f + c * (col + gap), r.y + 112f, col, 34f), MachineParts.Name(module), _item2);
                }
                Button(m.Buttons, new Rect(r.x + 40f + c * (col + gap), r.y + 152f + row++ * rowH, col, 52f), p.Done ? "✓ " + p.Title : p.Title, i, i == m.PracticeSelected);
            }
            int back = m.Practice.Count;
            Button(m.Buttons, new Rect(r.x + w * .5f - 330f, r.y + 430f, 240f, 48f), "Về menu chính", back, m.PracticeSelected == back);
            Button(m.Buttons, new Rect(r.x + w * .5f - 70f, r.y + 430f, 400f, 48f), m.PracticeComplete ? "Khởi động cỗ máy" : $"Khởi động cỗ máy ({m.PracticeDone}/{back} việc)",
                back + 1, m.PracticeSelected == back + 1, m.PracticeComplete);
        }

        void Settings(SettingsState s)
        {
            s.Buttons.Clear();
            var r = Panel(620f, 390f, "Cài đặt");
            for (int i = 0; i < SettingsState.RowCount; i++)
            {
                float y = r.y + 92f + i * 66f;
                if (i == s.Row) Round(new Rect(r.x + 36f, y - 4f, r.width - 72f, 56f), new Color(.93f, .81f, .59f, .55f), Gold, 10f, 0f);
                GUI.Label(new Rect(r.x + 52f, y, 160f, 48f), SettingsState.RowName(i), _text);
                var minus = new Rect(r.x + 214f, y + 4f, 42f, 40f); var plus = new Rect(r.x + 442f, y + 4f, 42f, 40f);
                Button(s.Buttons, minus, "−", i * 2, false); Button(s.Buttons, plus, "+", i * 2 + 1, false);
                var track = new Rect(minus.xMax + 16f, y + 20f, plus.x - minus.xMax - 32f, 8f);
                Round(track, Ink, Ink, 4f, 0f);
                float x = track.x + track.width * s.Fill(i);
                Round(new Rect(x - 10f, y + 14f, 20f, 20f), new Color(.93f, .64f, .27f), Ink, 10f);
                GUI.Label(new Rect(plus.xMax + 10f, y, 84f, 48f), s.ValueText(i), _text);
            }
            Button(s.Buttons, new Rect(r.x + 190f, r.y + 300f, r.width - 380f, 46f), "Quay lại", SettingsState.BackButton, false);
        }
    }
}
