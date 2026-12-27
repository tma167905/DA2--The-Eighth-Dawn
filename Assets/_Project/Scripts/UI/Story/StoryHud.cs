using SevenDays.Core;
using UnityEngine;

namespace SevenDays.UI.Story
{
    /// <summary>
    /// Vẽ nhật ký, đối chất, bảng khởi động và bốn kết thúc (IMGUI như GreyboxHud, chỉ đọc trạng thái). Nền bình minh là dải màu tự tạo,
    /// nên chạy được cả khi chưa gán ảnh cho trang nào.
    /// </summary>
    public sealed class StoryHud : MonoBehaviour
    {
        static readonly Color Paper = new Color(0.95f, 0.90f, 0.78f), Ink = new Color(0.22f, 0.15f, 0.11f), Cream = new Color(1f, 0.96f, 0.86f);

        GUIStyle _heading, _body, _bodyCenter, _footer, _hint, _paperTitle, _paperBody, _paperHint;
        Texture2D _paper, _shade, _dawn, _sun;
        readonly SevenDays.UI.Menu.MenuHud _menus = new SevenDays.UI.Menu.MenuHud();

        // Freeze only the 3D backdrop while the dialogue is paused. Keep input and UI live.
        Camera _camera;
        RenderTexture _backdrop;
        int _worldMask;

        void LateUpdate()
        {
            var services = GameContext.Services;
            bool full = services != null && services.TryGet(out StoryScreenState page) && page.Visible && page.Fullscreen;
            bool npc = services != null && services.TryGet(out DialogueState dlg) && dlg.Visible;
            if (!full && !npc) { RestoreWorld(); return; }

            var cam = Camera.main;
            if (_camera != cam || (_backdrop != null && (full || !_backdrop.IsCreated() ||
                _backdrop.width != Screen.width || _backdrop.height != Screen.height)) ||
                (_camera != null && !full && _backdrop == null)) RestoreWorld();
            if (cam == null || !cam.isActiveAndEnabled || cam.stereoEnabled) { RestoreWorld(); return; }

            if (_camera == null)
            {
                if (cam.targetTexture != null || cam.rect != new Rect(0, 0, 1, 1)) return;
                _camera = cam;
                _worldMask = cam.cullingMask;
                if (!full)
                {
                    if (Screen.width < 1 || Screen.height < 1) { RestoreWorld(); return; }
                    _backdrop = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
                    cam.targetTexture = _backdrop;
                    return; // Capture one scene frame before suppressing geometry.
                }
            }
            if (_backdrop != null && cam.targetTexture == _backdrop) cam.targetTexture = null;
            cam.cullingMask = 0;
        }

        void RestoreWorld()
        {
            if (_camera != null)
            {
                if (_backdrop != null && _camera.targetTexture == _backdrop) _camera.targetTexture = null;
                _camera.cullingMask = _worldMask;
            }
            _camera = null;
            if (_backdrop != null) RenderTexture.ReleaseTemporary(_backdrop);
            _backdrop = null;
        }

        void OnDisable() => RestoreWorld();

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_backdrop != null)
            {
                int depth = GUI.depth;
                GUI.depth = 10000;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _backdrop, ScaleMode.StretchToFill, false);
                GUI.depth = depth;
            }
            var s = GameContext.Services;
            if (s == null) return;
            bool hasDocument = s.TryGet(out DocumentState doc) && doc.Visible;
            bool hasScreen = s.TryGet(out StoryScreenState screen) && screen.Visible;
            bool hasMenu = s.TryGet(out MainMenuState menu) && menu.Visible;
            bool hasPause = s.TryGet(out PauseMenuState pause) && pause.Visible;
            bool hasQuiz = !hasDocument && s.TryGet(out BookReadState quiz) && quiz.Visible;
            bool hasManual = !hasDocument && s.TryGet(out RepairUiState repair) && repair.Visible && repair.ManualVisible;
            if (!hasDocument && !hasManual) _bookPage = 0;
            if (!hasDocument && !hasQuiz) _afterQuiz = false;
            if (!hasDocument && !hasQuiz && !hasManual && !hasScreen && !hasMenu && !hasPause) return;
            Ensure();
            GUI.depth = -500;   // trên HUD thường, dưới màn mờ chuyển khu
            if (hasMenu || hasPause)
            {
                s.TryGet(out SettingsState settings);
                if (hasMenu) _menus.DrawMain(menu, settings); else _menus.DrawPause(pause, settings);
                return;
            }
            if (hasDocument) { if (doc.Book != null) DrawBook(doc); else DrawDocument(doc); }
            else if (hasQuiz) DrawQuiz(s.Get<BookReadState>());
            else if (hasManual && s.TryGet(out SevenDays.Data.StoryCatalog story)) DrawManual(s.Get<RepairUiState>(), story);
            if (hasScreen) { if (screen.Fullscreen) DrawFullscreen(screen); else DrawPanel(screen); }
        }

        // Trang nhật ký vẽ trên màn ảo cao 720 rồi phóng theo màn thật: chữ to, rõ ở mọi độ phân giải.
        void DrawDocument(DocumentState d)
        {
            var screen = GUI.matrix;
            float k = Mathf.Max(0.75f, Screen.height / 720f), sw = Screen.width / k, sh = Screen.height / k;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float h = Mathf.Min(sh - 40f, 680f), w = Mathf.Min(sw - 60f, h * 1.05f);
            var r = new Rect((sw - w) * 0.5f, (sh - h) * 0.5f, w, h);
            GUI.DrawTexture(r, d.Background != null ? d.Background : _paper, ScaleMode.StretchToFill);
            _paperTitle.font = _paperBody.font = d.Font;
            GUI.Label(new Rect(r.x + 60f, r.y + 46f, w - 120f, 48f), string.IsNullOrEmpty(d.Heading) ? d.Title : d.Heading, _paperTitle);
            GUI.Label(new Rect(r.x + 60f, r.y + 104f, w - 120f, h - 190f), d.Body, _paperBody);
            string turn = d.PageCount > 1
                ? "Chuột trái: trang sau   ·   chuột phải: trang trước\nEsc: gấp lại"
                : "Bấm chuột trái để gấp lại";
            if (FirstTimeHints.Show("document")) GUI.Label(new Rect(r.x + 30f, r.yMax - 78f, w - 60f, 56f), turn, _paperHint);
            GUI.matrix = screen;
        }

        // ---------- quyển sổ mở hai trang, lật được: nhật ký, sách hướng dẫn, sổ tay lúc sửa máy ----------
        struct Spread { public string LeftHead, LeftBody, RightHead, RightBody; public Texture2D LeftFigure, RightFigure; public bool Torn; public int Size; }

        const float TurnTime = 0.45f;
        const float BookAspect = 1632f / 1108f, Spine = 0.4885f;   // tỉ lệ ảnh sổ và vị trí gáy
        Spread _now, _before;
        int _bookPage, _turnDir;   // _bookPage 0 = sổ đang gấp
        float _turnStart;
        bool _afterQuiz;   // vừa trả lời đúng: lật từ trang câu hỏi sang trang đầu của sách
        readonly DocumentState _manual = new DocumentState { Page = 1, PageCount = 1 };

        /// <summary>Sổ tay [M] ở màn sửa: trái là bảng tra triệu chứng của mô-đun, phải là cách làm việc đang chọn.</summary>
        void DrawManual(RepairUiState r, SevenDays.Data.StoryCatalog story)
        {
            var look = story.GuideBooks.Length > 0 ? story.GuideBooks[0] : story.Diary;
            if (look == null) return;
            _manual.Book = look.Book; _manual.BookTorn = look.BookTorn; _manual.BookPage = look.BookPage; _manual.Font = look.Font; _manual.TextSize = look.TextSize;
            _manual.Heading = RepairSymptoms.Heading; _manual.Body = r.ManualSymptoms;
            _manual.RightHeading = r.ManualTitle; _manual.RightBody = PlayerText.Names(r.ManualText);
            DrawBook(_manual, false);
        }

        /// <summary>Lần mở sách đầu tiên: trái là lời dặn trong sách, phải là câu hỏi với các đáp án bấm được.</summary>
        void DrawQuiz(BookReadState b)
        {
            b.Buttons.Clear();
            var look = b.Book != null ? b.Book.Document : null;
            if (look == null) return;
            var screen = GUI.matrix;
            var r = OpenBook(out float k, out float sw, out _);
            Fonts(look.Font);
            var o = b.Book.Options;
            string all = b.Book.Question;
            for (int i = 0; i < o.Length; i++) all += "\n\n" + (i + 1) + ". " + o[i];
            _now = new Spread { LeftHead = b.Book.Title, LeftBody = b.Book.Body, RightHead = string.Empty, RightBody = all, Size = look.TextSize };
            _afterQuiz = true;

            HalfTexture(r, look.Book, false); HalfTexture(r, look.Book, true);
            PageText(r, _now, false);
            var page = PageArea(r, true, false);
            float y = page.y + 10f;
            _bookText.fontSize = look.TextSize; _bookText.fontStyle = FontStyle.Bold;
            y += Put(new GUIContent(b.Book.Question), page.x, y, page.width) + 14f;
            _bookText.fontStyle = FontStyle.Normal;
            var mouse = new Vector2(Event.current.mousePosition.x, Event.current.mousePosition.y);
            for (int i = 0; i < o.Length; i++)
            {
                var text = new GUIContent((i + 1) + ". " + o[i]);
                float h = _bookText.CalcHeight(text, page.width - 8f) + 14f;
                var box = new Rect(page.x - 6f, y, page.width + 12f, h);
                Tint(new Color(0.55f, 0.33f, 0.16f, box.Contains(mouse) ? 0.34f : 0.14f)); GUI.DrawTexture(box, Texture2D.whiteTexture); Tint(Color.white);
                GUI.Label(new Rect(page.x + 4f, y + 7f, page.width - 8f, h - 10f), text, _bookText);
                b.Buttons.Add(new Rect(box.x * k, box.y * k, box.width * k, box.height * k), i);
                y += h + 10f;
            }
            if (!string.IsNullOrEmpty(b.Feedback))
            {
                var ink = _bookText.normal.textColor;
                _bookText.normal.textColor = _bookText.hover.textColor = new Color(0.62f, 0.20f, 0.10f);
                Put(new GUIContent(b.Feedback), page.x, y + 4f, page.width);
                _bookText.normal.textColor = _bookText.hover.textColor = ink;
            }
            GUI.matrix = screen;
        }

        float Put(GUIContent text, float x, float y, float w)
        {
            float h = _bookText.CalcHeight(text, w);
            GUI.Label(new Rect(x, y, w, h + 4f), text, _bookText);
            return h;
        }

        void Fonts(Font f) => _diaryTitle.font = _diaryBody.font = _diaryNote.font = _paperTitle.font = _paperBody.font = _bookText.font = f;

        /// <summary>Phủ mờ nền, chuyển sang màn ảo cao 720 và trả về khung quyển sổ đang mở. Nơi gọi tự trả lại GUI.matrix.</summary>
        static Rect OpenBook(out float k, out float sw, out float sh)
        {
            k = Mathf.Max(0.75f, Screen.height / 720f); sw = Screen.width / k; sh = Screen.height / k;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            Tint(new Color(0f, 0f, 0f, 0.45f)); GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture); Tint(Color.white);
            float w = Mathf.Min(sw - 40f, (sh - 100f) * BookAspect), h = w / BookAspect;
            return new Rect((sw - w) * 0.5f, (sh - h) * 0.5f - 12f, w, h);
        }

        void DrawBook(DocumentState d, bool hints = true)
        {
            if (d.Page != _bookPage)
            {
                _before = _now;
                _now = new Spread { LeftHead = d.Heading, LeftBody = d.Body, RightHead = d.RightHeading, RightBody = d.RightBody, LeftFigure = d.Figure, RightFigure = d.RightFigure, Torn = d.Torn, Size = d.TextSize };
                _turnDir = _bookPage == 0 ? (_afterQuiz ? 1 : 0) : d.Page > _bookPage ? 1 : -1;
                _bookPage = d.Page; _turnStart = Time.unscaledTime;
            }
            _afterQuiz = false;
            var screen = GUI.matrix;
            var r = OpenBook(out _, out float sw, out _);
            Fonts(d.Font);

            float age = Time.unscaledTime - _turnStart;
            float t = _turnDir == 0 ? 1f : Mathf.Clamp01(age / TurnTime);
            if (t >= 1f) { Half(d, r, _now, false); Half(d, r, _now, true); }
            else
            {
                // Dưới tờ đang lật: một bên là mặt cũ chưa bị che, bên kia là mặt mới vừa lộ ra.
                bool forward = _turnDir > 0;
                Half(d, r, forward ? _before : _now, false);
                Half(d, r, forward ? _now : _before, true);
                float angle = Mathf.SmoothStep(0f, 1f, t) * Mathf.PI;
                bool firstHalf = angle < Mathf.PI * 0.5f;
                Leaf(d, r, firstHalf ? _before : _now, forward == firstHalf, Mathf.Abs(Mathf.Cos(angle)), Mathf.Sin(angle));
            }

            if (hints && FirstTimeHints.Show("document"))
                GUI.Label(new Rect(0f, r.yMax + 4f, sw, 34f), d.PageCount > 1
                    ? "Chuột trái: trang sau   ·   chuột phải: trang trước   ·   Esc: gấp lại" : "Bấm chuột trái để gấp lại", _footer);
            GUI.matrix = screen;
        }

        static void Tint(Color c) => GUI.color = c;

        /// <summary>Một nửa quyển sổ (kèm bìa) và chữ trên trang đó.</summary>
        void Half(DocumentState d, Rect r, Spread s, bool right)
        {
            HalfTexture(r, s.Torn ? d.BookTorn : d.Book, right);
            PageText(r, s, right);
        }

        static void HalfTexture(Rect r, Texture2D t, bool right)
        {
            float u = right ? Spine : 0f, uw = right ? 1f - Spine : Spine;
            GUI.DrawTextureWithTexCoords(new Rect(r.x + r.width * u, r.y, r.width * uw, r.height), t, new Rect(u, 0f, uw, 1f));
        }

        /// <summary>Tờ giấy đang lật: bóp ngang về phía gáy, mép ngoài nhấc lên, tối dần khi dựng đứng.</summary>
        void Leaf(DocumentState d, Rect r, Spread s, bool right, float open, float lift)
        {
            var old = GUI.matrix;
            var pivot = new Vector3(r.x + r.width * Spine, r.y + r.height * 0.5f, 0f);
            var bend = Matrix4x4.identity;
            bend.m00 = Mathf.Max(0.01f, open);
            bend.m10 = (right ? -0.16f : 0.16f) * lift;
            GUI.matrix = old * Matrix4x4.Translate(pivot) * bend * Matrix4x4.Translate(-pivot);
            float g = 1f - 0.28f * lift;
            Tint(new Color(g, g, g, 1f));
            HalfTexture(r, d.BookPage, right);
            PageText(r, s, right);
            Tint(Color.white);
            GUI.matrix = old;
        }

        void PageText(Rect r, Spread s, bool right)
        {
            string head = right ? s.RightHead : s.LeftHead, body = right ? s.RightBody : s.LeftBody;
            bool torn = right && s.Torn;
            var a = PageArea(r, right, torn);
            if (torn) { GUI.Label(new Rect(a.x, a.y, a.width, r.height * 0.72f), body, _diaryNote); return; }
            if (s.Size > 0) { GuideText(a, head, body, right ? s.RightFigure : s.LeftFigure, s.Size); return; }
            if (!string.IsNullOrEmpty(head)) GUI.Label(new Rect(a.x, a.y, a.width, 40f), head, _diaryTitle);
            GUI.Label(new Rect(a.x, a.y + 48f, a.width, a.height - 48f), body, _diaryBody);
        }

        static Rect PageArea(Rect r, bool right, bool torn)
            => new Rect(r.x + r.width * (torn ? 0.575f : right ? 0.545f : 0.105f), r.y + r.height * 0.09f, r.width * (torn ? 0.33f : 0.345f), r.height * 0.76f);

        /// <summary>Trang sách hướng dẫn: tiêu đề (xuống dòng được), hình minh họa, rồi chữ; trang dài thì chữ nhỏ lại cho vừa giấy.</summary>
        void GuideText(Rect a, string head, string body, Texture2D figure, int size)
        {
            float y = a.y;
            if (!string.IsNullOrEmpty(head))
            {
                _bookText.fontSize = 27; _bookText.fontStyle = FontStyle.Bold;
                y += Put(new GUIContent(head), a.x, y, a.width) + 10f;
                _bookText.fontStyle = FontStyle.Normal;
            }
            if (figure != null)
            {
                float h = Mathf.Min(104f, a.width * figure.height / figure.width), w = h * figure.width / figure.height;
                GUI.DrawTexture(new Rect(a.x + (a.width - w) * 0.5f, y, w, h), figure, ScaleMode.ScaleToFit);
                y += h + 12f;
            }
            if (string.IsNullOrEmpty(body)) return;
            var text = new GUIContent(body);
            for (_bookText.fontSize = size; _bookText.fontSize > 15 && _bookText.CalcHeight(text, a.width) > a.yMax - y; _bookText.fontSize--) { }
            Put(text, a.x, y, a.width);
        }

        void DrawPanel(StoryScreenState p)
        {
            // Khung thoại chung: tiêu đề (tên người nói hoặc "T = 100 %") lên bảng tên.
            {
                string hint = HintOf(p);
                float fw = SevenDays.UI.DialogueFrame.Width(880f);
                string text = SevenDays.UI.DialogueFrame.StripLeadingName(p.Body, p.Heading);
                var choices = new System.Collections.Generic.List<string>(p.Choices);
                var fr = new Rect((Screen.width - fw) * 0.5f, 0f, fw, SevenDays.UI.DialogueFrame.Height(fw, text, choices, hint));
                fr.y = Screen.height - fr.height - 24f * SevenDays.UI.DialogueFrame.Scale;
                if (p.Image != null)
                {
                    float ih = Mathf.Min(fr.y - 80f, Screen.height * 0.55f), iw = ih * p.Image.width / p.Image.height;
                    if (ih > 80f) GUI.DrawTexture(new Rect((Screen.width - iw) * 0.5f, fr.y - ih - 56f, iw, ih), p.Image, ScaleMode.ScaleToFit);
                }
                if (SevenDays.UI.DialogueFrame.Draw(fr, p.Heading, text, choices, hint)) return;
            }
            float w = Mathf.Min(Screen.width - 60f, 900f), inner = w - 72f;
            string body = p.Body;
            for (int i = 0; i < p.Choices.Count; i++) body += $"\n\n[{i + 1}] {p.Choices[i]}";
            var content = new GUIContent(body);
            float bodyHeight = _body.CalcHeight(content, inner);
            float headHeight = string.IsNullOrEmpty(p.Heading) ? 0f : 46f;
            float h = bodyHeight + headHeight + 96f;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 48f, w, h);
            GUI.DrawTexture(r, _shade);
            if (p.Image != null)   // hình minh họa (vd. bức ký họa) đặt trên khung thoại
            {
                float ih = Mathf.Min(r.y - 40f, Screen.height * 0.55f), iw = ih * p.Image.width / p.Image.height;
                if (ih > 80f) GUI.DrawTexture(new Rect((Screen.width - iw) * 0.5f, r.y - ih - 16f, iw, ih), p.Image, ScaleMode.ScaleToFit);
            }
            if (headHeight > 0f) GUI.Label(new Rect(r.x + 36f, r.y + 20f, inner, 40f), p.Heading, _hint);
            GUI.Label(new Rect(r.x + 36f, r.y + 28f + headHeight, inner, bodyHeight), content, _body);
            GUI.Label(new Rect(r.x + 36f, r.yMax - 46f, inner, 30f), p.Hint, _hint);
        }

        void DrawFullscreen(StoryScreenState p)
        {
            var full = new Rect(0f, 0f, Screen.width, Screen.height);
            if (p.Image != null) { GUI.DrawTexture(full, p.Image, ScaleMode.ScaleAndCrop); GUI.DrawTexture(new Rect(0f, Screen.height * 0.25f, Screen.width, Screen.height * 0.5f), _shade); }
            else if (p.Dawn)
            {
                GUI.DrawTexture(full, _dawn);
                float size = Screen.height * 0.9f;
                GUI.DrawTexture(new Rect((Screen.width - size) * 0.5f, Screen.height * 0.86f - size * 0.5f, size, size), _sun);
            }
            else { var old = GUI.color; GUI.color = Color.black; GUI.DrawTexture(full, Texture2D.whiteTexture); GUI.color = old; }

            // Chữ vẽ trên màn ảo cao 720 rồi phóng theo màn thật, nên to như nhau ở mọi độ phân giải.
            var screen = GUI.matrix;
            float k = Mathf.Max(0.75f, Screen.height / 720f), sw = Screen.width / k, sh = Screen.height / k;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float w = Mathf.Min(sw - 120f, 960f), x = (sw - w) * 0.5f;
            if (p.Flipping) DrawFlip(p, x, w, sw, sh);
            else
            {
                var head = new GUIContent(p.Heading); var body = new GUIContent(p.Body);
                float hh = string.IsNullOrEmpty(p.Heading) ? 0f : _heading.CalcHeight(head, w), bh = _bodyCenter.CalcHeight(body, w);
                float y = sh * 0.45f - (hh + bh) * 0.5f;
                if (hh > 0f) GUI.Label(new Rect(x, y, w, hh), head, _heading);
                GUI.Label(new Rect(x, y + hh + 18f, w, bh), body, _bodyCenter);
                if (!string.IsNullOrEmpty(p.Footer)) GUI.Label(new Rect(x, y + hh + bh + 40f, w, 70f), p.Footer, _footer);
            }
            GUI.Label(new Rect(x, sh - 60f, w, 34f), HintOf(p), _footer);
            GUI.matrix = screen;
        }

        /// <summary>"Bấm chuột trái để tiếp tục" chỉ ở trang đầu tiên của đoạn thoại đầu tiên; các lựa chọn riêng (khởi động, chơi lại) giữ nguyên.</summary>
        static string HintOf(StoryScreenState p)
            => p.Hint != StoryPlayer.NextHint ? p.Hint : FirstTimeHints.Show("story", p.Heading + p.Body) ? p.Hint : string.Empty;

        // ---------- số 3 lật thành 7 (GDD v3.4 §9.5, SE) ----------
        int _flipSeen = -1;
        float _flipStart;
        const float FlipHold = 1.4f, FlipHalf = 0.35f;

        /// <summary>Tên ngày và con số lớn: giữ một lúc, gập dọc lại rồi mở ra thành ngày thật.</summary>
        void DrawFlip(StoryScreenState p, float x, float w, float sw, float sh)
        {
            if (p.FlipSerial != _flipSeen) { _flipSeen = p.FlipSerial; _flipStart = Time.unscaledTime; }
            float t = Time.unscaledTime - _flipStart;
            bool after = t >= FlipHold + FlipHalf;
            float scaleY = t < FlipHold ? 1f : t < FlipHold + FlipHalf ? 1f - (t - FlipHold) / FlipHalf : Mathf.Clamp01((t - FlipHold - FlipHalf) / FlipHalf);
            string name = after ? p.FlipTo : p.FlipFrom;
            string number = (after ? p.FlipToNumber : p.FlipFromNumber).ToString();

            float cy = sh * 0.40f;
            GUI.Label(new Rect(x, cy - 140f, w, 60f), name, _heading);
            var old = GUI.matrix;
            var pivot = new Vector3(sw * 0.5f, cy + 40f, 0f);
            GUI.matrix = old * Matrix4x4.Translate(pivot) * Matrix4x4.Scale(new Vector3(1f, Mathf.Max(0.02f, scaleY), 1f)) * Matrix4x4.Translate(-pivot);
            GUI.Label(new Rect(x, cy - 60f, w, 200f), number, _flipNumber);
            GUI.matrix = old;
        }

        GUIStyle _flipNumber, _diaryTitle, _diaryBody, _diaryNote, _bookText;

        void Ensure()
        {
            if (_heading != null) return;
            _body = Style(23, Cream, TextAnchor.UpperLeft);
            _bodyCenter = new GUIStyle(_body) { alignment = TextAnchor.UpperCenter, fontSize = 30 };
            _heading = Style(46, Cream, TextAnchor.MiddleCenter); _heading.fontStyle = FontStyle.Bold;
            _footer = Style(20, new Color(1f, 0.93f, 0.80f, 0.85f), TextAnchor.UpperCenter);
            _hint = Style(17, new Color(1f, 0.80f, 0.45f), TextAnchor.MiddleLeft);
            _paperTitle = Style(30, Ink, TextAnchor.MiddleLeft); _paperTitle.fontStyle = FontStyle.Bold;
            _paperBody = Style(26, Ink, TextAnchor.UpperLeft);
            _diaryTitle = new GUIStyle(_paperTitle) { fontSize = 30 };
            _diaryBody = new GUIStyle(_paperBody) { fontSize = 27 };
            _bookText = new GUIStyle(_paperBody);
            _diaryNote = new GUIStyle(_diaryBody) { fontSize = 23, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.45f, 0.33f, 0.24f) }, hover = { textColor = new Color(0.45f, 0.33f, 0.24f) } };
            _paperHint = Style(20, new Color(0.45f, 0.33f, 0.24f), TextAnchor.MiddleCenter);

            _flipNumber = Style(150, Cream, TextAnchor.MiddleCenter); _flipNumber.fontStyle = FontStyle.Bold;
            _paper = Solid(Paper); _shade = Solid(new Color(0.07f, 0.06f, 0.10f, 0.86f));
            _dawn = Gradient(new Color(0.96f, 0.62f, 0.36f), new Color(0.62f, 0.36f, 0.42f), new Color(0.13f, 0.14f, 0.28f));
            _sun = Glow(new Color(1f, 0.86f, 0.58f));
        }

        static GUIStyle Style(int size, Color color, TextAnchor anchor)
            => new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = true, normal = { textColor = color }, hover = { textColor = color } };

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        /// <summary>Dải màu dọc ba mốc, từ chân trời (dưới) lên đỉnh trời.</summary>
        static Texture2D Gradient(Color bottom, Color middle, Color top)
        {
            const int n = 128;
            var t = new Texture2D(1, n) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < n; i++)
            {
                float v = i / (n - 1f);
                t.SetPixel(0, i, v < 0.4f ? Color.Lerp(bottom, middle, v / 0.4f) : Color.Lerp(middle, top, (v - 0.4f) / 0.6f));
            }
            t.Apply();
            return t;
        }

        /// <summary>Quầng sáng tròn tan dần ra ngoài.</summary>
        static Texture2D Glow(Color c)
        {
            const int n = 128;
            var t = new Texture2D(n, n) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x / (n - 1f) - 0.5f, y / (n - 1f) - 0.5f).magnitude * 2f;
                    float a = Mathf.Clamp01(1f - d);
                    t.SetPixel(x, y, new Color(c.r, c.g, c.b, d < 0.16f ? 1f : a * a * 0.8f));
                }
            t.Apply();
            return t;
        }

        void OnDestroy()
        {
            foreach (var t in new[] { _paper, _shade, _dawn, _sun }) if (t != null) Destroy(t);
        }
    }
}
