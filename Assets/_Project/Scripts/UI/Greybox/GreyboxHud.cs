using System.Text;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.UI.Greybox
{
    /// <summary>
    /// HUD greybox bằng IMGUI (placeholder, không đồ họa): lời nhắc tương tác, giờ, mục tiêu, bảng sửa chữa.
    /// UI thật (uGUI/TMP) làm ở giai đoạn gameplay (Docs/14). Đọc dữ liệu qua GameContext.Services.
    /// </summary>
    public sealed class GreyboxHud : MonoBehaviour
    {
        readonly BagWatchHud _bagWatch = new BagWatchHud();
        GUIStyle _box, _label, _panel, _tutorial, _toast;

        void Awake()
        {
            if (GetComponent<Story.StoryHud>() == null) gameObject.AddComponent<Story.StoryHud>();
        }

        // Mọi phần HUD vẽ trên màn ảo cao 720 rồi phóng theo màn thật, để chữ cỡ 20 luôn dễ đọc ở mọi độ phân giải.
        const float RefHeight = 720f;
        static float UiScale => Mathf.Max(0.75f, Screen.height / RefHeight);
        static float SW => Screen.width / UiScale;
        static float SH => Screen.height / UiScale;

        void OnGUI()
        {
            var services = GameContext.Services;
            if (services == null || Event.current.type != EventType.Repaint) return;
            if (services.TryGet<StoryScreenState>(out var overlay) && overlay.Visible && overlay.Fullscreen) return;
            if (services.TryGet<MainMenuState>(out var menu) && menu.Visible) return;   // menu chính che toàn màn, HUD không vẽ đè lên
            EnsureStyles();
            var screenMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1f));
            DrawHud(services);
            GUI.matrix = screenMatrix;
        }

        // Bảng tên nhỏ trên đầu nhân vật và trên cửa; chỉ hiện lúc đang đi lại.
        static void DrawWorldLabels(ServiceRegistry services)
        {
            if (!services.TryGet<WorldLabelState>(out var labels) || !services.TryGet<GameStateStack>(out var state) || state.Current != GameState.Playing) return;
            var cam = Camera.main;
            if (cam == null) return;
            var hud = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            foreach (var l in labels.Entries)
            {
                if (l.Alpha <= 0.01f) continue;
                var p = cam.WorldToScreenPoint(l.Position);
                if (p.z > 0.1f) DialogueFrame.SmallPlate(new Vector2(p.x, Screen.height - p.y), l.Text, l.Alpha);
            }
            GUI.matrix = hud;
        }

        void DrawHud(ServiceRegistry services)
        {
            DrawWorldLabels(services);

            if (services.TryGet<InteractionPromptState>(out var prompt))
            {
                float y = SH - 110f;
                if (prompt.Visible)
                {
                    y = string.IsNullOrEmpty(prompt.LockedReason) ? NoticeBox(prompt.Text, y, false) : LockedBox(prompt.Text, PlayerText.Names(prompt.LockedReason), y);
                }
                if (!string.IsNullOrEmpty(prompt.Feedback) && Time.unscaledTime < prompt.FeedbackUntil && !(prompt.Visible && prompt.Feedback == prompt.LockedReason))   // lý do đã ghi cạnh ổ khóa
                    NoticeBox(prompt.Feedback, y - 8f, true);
            }

            bool reading = services.TryGet<DocumentState>(out var page) && page.Visible || services.TryGet<BookReadState>(out var quiz) && quiz.Visible
                || services.TryGet<RepairUiState>(out var bay) && bay.Visible && bay.ManualVisible;   // trang giấy phủ gần hết màn: giờ và mục tiêu nhường chỗ
            // Bảng nào đang mở giữa màn thì giờ và mục tiêu cũng nhường chỗ, không chồng lên nhau.
            bool panel = services.TryGet<BagWatchState>(out var bag) && bag.Mode != BagWatchMode.None
                || services.TryGet<CraftMenuState>(out var bench) && bench.Visible || services.TryGet<PortalMenuState>(out var gate) && gate.Visible;
            if (services.TryGet<TimeManager>(out var time) && !reading && !panel)
            {
                services.TryGet(out TutorialSettings tut); services.TryGet(out WorldState tw);
                services.TryGet(out WatchTracker tWatch);
                bool prologue = tw != null && PrologueRules.IsActive(tWatch != null && tWatch.TrapEnabled, time, tw);
                bool tutorial = tw != null && (TutorialRules.IsActive(tut, time, tw) || prologue);
                DrawClock(time, tutorial, services);
                if (Repairing(services)) { }   // màn sửa đã có tên việc và chỉ dẫn riêng
                else if (prologue) { var hint = PrologueRules.Hint(tw); if (hint != null) GuideText(hint); }
                else if (tutorial) DrawTutorial(tw);
                else if (time.Phase == DayPhase.Day || time.Phase == DayPhase.Night) DrawMainGoal(services);
            }
            if (!reading && services.TryGet<ToastState>(out var toast) && Time.unscaledTime < toast.Until && !(services.TryGet<PauseMenuState>(out var paused) && paused.Visible))   // bảng tạm dừng có dòng báo riêng
            {
                var hudMatrix = GUI.matrix;
                GUI.matrix = Matrix4x4.identity;   // khung thoại tự tính theo màn thật
                // Thoại ngắn ("Nolan: ...") hiện trong khung thoại, tên lên bảng tên.
                string body = DialogueFrame.SplitSpeaker(toast.Text, out var who);
                if (who.Length > 0) body = body.Replace("\n" + who + ": ", "\n");
                bool repairing = Repairing(services);
                float tw = DialogueFrame.Width(repairing ? 560f : 640f);
                var tr = new Rect(repairing ? RepairUiState.BoardLeft * UiScale : (Screen.width - tw) * 0.5f, (repairing ? 4f : 88f)   // dưới dòng giờ và mục tiêu
                     * DialogueFrame.Scale + (who.Length > 0 ? DialogueFrame.PlateHeight * 0.6f : 0f), tw, DialogueFrame.Height(tw, body, null, null, DialogueFrame.NoticeSize));
                if (!DialogueFrame.Draw(tr, who, body, null, null, -1, DialogueFrame.NoticeSize))
                {
                    var text = new GUIContent(toast.Text);
                    GUI.matrix = hudMatrix;
                    GUI.Box(new Rect((SW - 640f) * 0.5f, 88f, 640f, Mathf.Max(44f, _toast.CalcHeight(text, 640f))), text, _toast);
                }
                GUI.matrix = hudMatrix;
            }
            if (services.TryGet<PauseMenuState>(out var pause) && services.TryGet<GameStateStack>(out var play))
            {
                pause.Gear.Clear();
                if (play.Current == GameState.Playing) DrawGear(pause.Gear);
            }
            if (services.TryGet<PortalMenuState>(out var portal) && portal.Visible) DrawPortal(portal);
            if (services.TryGet<RestPromptState>(out var rest) && rest.Visible) DrawRest(rest, time);
            if (services.TryGet<CraftMenuState>(out var craft) && craft.Visible)
            {
                if (string.IsNullOrEmpty(craft.Title)) DrawCraftCards(services, craft);
                else DrawQuestPanel(craft);
            }
            if (services.TryGet<RepairUiState>(out var rep) && rep.Visible && !rep.ManualVisible) DrawRepair(rep);
            if (services.TryGet<DialogueState>(out var dlg) && dlg.Visible)
            {
                var hudMatrix = GUI.matrix;
                GUI.matrix = Matrix4x4.identity;
                DrawDialogue(dlg);
                GUI.matrix = hudMatrix;
            }
            if (services.TryGet<BagWatchState>(out var bw) && bw.Mode != BagWatchMode.None && !reading)
            {
                if (bw.Mode == BagWatchMode.Bag) _bagWatch.DrawBag(services, bw, SW, SH, UiScale);
                else _bagWatch.DrawWatch(services, bw, time, SW, SH, UiScale);
            }
        }

        void DrawTutorial(WorldState w)
        {
            string step = TutorialRules.CurrentStep(w) ?? "Xong! Chuẩn bị vào Ngày đầu tiên…";
            GuideText("Nhiệm vụ 1: " + step);
        }

        // Hướng dẫn nằm ở đáy màn hình, tách khỏi khung thoại: không nhân vật nào đọc hướng dẫn.
        void GuideText(string text)
        {
            var content = new GUIContent(text);
            float w = Mathf.Min(SW - 40f, _tutorial.CalcSize(content).x + 36f), h = Mathf.Max(44f, _tutorial.CalcHeight(content, w));
            GUI.Box(new Rect((SW - w) * 0.5f, SH - 16f - h, w, h), content, _tutorial);
        }

        void DrawMainGoal(ServiceRegistry s)
        {
            if (!s.TryGet(out WorldState w) || !s.TryGet(out KnowledgeState k)) return;
            s.TryGet(out Inventory inv);
            _goalLines.Clear(); _goalNumbers.Clear();
            bool inspect = InspectRules.IsActive(w);
            if (inspect)
            {
                _goalLines.Add(InspectRules.Label(w)); _goalNumbers.Add(0);
                s.TryGet(out MachineState machine);
                foreach (var m in InspectRules.Modules) { _goalLines.Add("•  " + MachineParts.Name(m) + ": " + (w.IsSet(InspectRules.Seen(m)) ? LeftToFix(machine, m) : "chưa xem")); _goalNumbers.Add(0); }
            }
            else foreach (var g in GoalLog.Numbered(w, DailyGoals.Open(w, k, inv))) { _goalLines.Add(g.Label); _goalNumbers.Add(g.Number); }

            // Việc mới (số chưa thấy) thì báo; việc cũ đổi chặng hay đổi số đếm thì không.
            bool added = false;
            foreach (int n in _goalNumbers) if (!_goalSeen.Contains(n)) added = true;
            if (added)
            {
                _goalFresh.Clear();
                foreach (int n in _goalNumbers) if (!_goalSeen.Contains(n)) _goalFresh.Add(n);
                _goalSince = Time.unscaledTime;
            }
            _goalSeen.Clear(); _goalSeen.UnionWith(_goalNumbers);
            bool fresh = Time.unscaledTime - _goalSince < NewGoalSeconds;

            // Việc cũ luôn còn đó, việc mới chèn phía sau. Dài quá thì bớt việc cũ ở giữa danh sách, không giấu việc mới.
            var old = new System.Text.StringBuilder(); var add = new System.Text.StringBuilder();
            int newCount = 0, shown = 0, hidden = 0;
            if (fresh) foreach (int n in _goalNumbers) if (_goalFresh.Contains(n)) newCount++;
            for (int i = 0; i < _goalLines.Count; i++)
            {
                if (fresh && _goalFresh.Contains(_goalNumbers[i])) { add.Append(add.Length > 0 ? "\n" : "").Append(_goalLines[i]); continue; }
                if (!inspect && shown >= Mathf.Max(1, MaxGoals - newCount)) { hidden++; continue; }
                shown++;
                old.Append(old.Length > 0 ? "\n" : "").Append(_goalLines[i]);
            }
            if (hidden > 0) old.Append($"\nvà {hidden} nhiệm vụ khác trong nhật ký");
            bool talking = s.TryGet(out ToastState toast) && Time.unscaledTime < toast.Until;   // khung thoại nằm ngay bên trái: bảng hẹp lại cho khỏi chồng
            GoalPanel(old.ToString(), add.ToString(), talking ? Mathf.Clamp(SW * .5f - 372f, 220f, 400f) : 400f);
        }

        static string LeftToFix(MachineState machine, string module)
        {
            int left = 0;
            if (machine != null) foreach (var t in machine.Tasks) if (t.module == module && !machine.IsCompleted(t.id)) left++;
            return left == 0 ? "đang chạy tốt" : $"cần sửa {left} việc";
        }

        const int MaxGoals = 6;
        readonly System.Collections.Generic.List<string> _goalLines = new System.Collections.Generic.List<string>();
        readonly System.Collections.Generic.List<int> _goalNumbers = new System.Collections.Generic.List<int>();
        readonly System.Collections.Generic.HashSet<int> _goalSeen = new System.Collections.Generic.HashSet<int>(), _goalFresh = new System.Collections.Generic.HashSet<int>();

        const float NewGoalSeconds = 8f;
        float _goalSince;
        GUIStyle _goalText, _goalNew;

        // Nhiệm vụ ở góc phải, trên nền tối để đọc được trên nền trời sáng. Việc cũ ở trên, việc mới ở dưới dòng báo và có vạch vàng.
        void GoalPanel(string old, string added, float maxWidth)
        {
            if (_goalText == null)
            {
                _goalText = new GUIStyle(_clockSmall) { alignment = TextAnchor.UpperLeft };
                _goalNew = new GUIStyle(_goalText) { fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, .82f, .35f) } };
            }
            GUIContent a = new GUIContent(old), b = new GUIContent(added);
            float w = 150f;
            if (old.Length > 0) w = Mathf.Max(w, _goalText.CalcSize(a).x + 4f);
            if (added.Length > 0) w = Mathf.Max(w, _goalText.CalcSize(b).x + 4f);
            w = Mathf.Min(w, maxWidth);
            float ha = old.Length > 0 ? _goalText.CalcHeight(a, w) : 0f, hb = added.Length > 0 ? 22f + _goalText.CalcHeight(b, w) : 0f, gap = ha > 0f && hb > 0f ? 6f : 0f;
            var r = new Rect(SW - w - 26f, 42f, w + 18f, ha + gap + hb + 6f);
            Paint(r, new Color(.05f, .11f, .13f, .62f));
            if (ha > 0f) GUI.Label(new Rect(r.x + 9f, r.y + 3f, w, ha), a, _goalText);
            if (hb <= 0f) return;
            float y = r.y + 3f + ha + gap;
            Paint(new Rect(r.x - 4f, y - 3f, 4f, hb + 6f), new Color(1f, .82f, .35f, .95f));
            GUI.Label(new Rect(r.x + 9f, y, w, 22f), "NHIỆM VỤ MỚI", _goalNew);
            GUI.Label(new Rect(r.x + 9f, y + 22f, w, hb - 22f), b, _goalText);
        }

        void DrawClock(TimeManager t, bool tutorial, ServiceRegistry services)
        {
            string head;
            switch (t.Phase)
            {
                case DayPhase.DayOpening when tutorial: head = ""; break;
                case DayPhase.DayOpening: head = $"Ngày {t.Day}"; if (FirstTimeHints.Show("dayopen")) GuideText("Bấm phím Space để bắt đầu ngày"); break;
                case DayPhase.DayEnd: head = $"Kết ngày {t.Day}"; if (FirstTimeHints.Show("dayend")) GuideText("Bấm phím Space để sang ngày mới"); break;
                case DayPhase.Expired: head = "Hết thời gian"; break;
                default:
                    int sec = Mathf.CeilToInt(t.PhaseRemaining);
                    head = $"{DayLabel(t, services)}{(t.IsNight ? "Tối" : "Sáng")} {sec / 60:00}:{sec % 60:00}";
                    if (t.Phase == DayPhase.Day && t.PhaseRemaining <= TimeManager.WarnBeforeNightSeconds) head += "  (sắp tối)";
                    if (t.Phase == DayPhase.Night && t.PhaseRemaining <= TimeManager.WarnBeforeDawnSeconds) head += "  (sắp sáng)";
                    break;
            }
            if (head.Length > 0)
            {
                float hw = _clock.CalcSize(new GUIContent(head)).x + 4f;
                Paint(new Rect(SW - hw - 26f, 5f, hw + 18f, 35f), new Color(.05f, .11f, .13f, .62f));
                GUI.Label(new Rect(SW - hw - 17f, 5f, hw, 35f), head, _clock);
                if ((t.Phase == DayPhase.Day || t.Phase == DayPhase.Night) && WatchLost(services))
                {
                    var mark = new Rect(SW - hw - 61f, 5f, 35f, 35f);
                    Paint(mark, new Color(1f, .82f, .35f, .95f));
                    if (_warnMark == null) _warnMark = new GUIStyle(_clock) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(.05f, .11f, .13f) } };
                    GUI.Label(mark, "!", _warnMark);
                }
            }
            if ((t.Phase == DayPhase.DayOpening && !tutorial) || t.Phase == DayPhase.DayEnd)
                GUI.Box(new Rect((SW - 520f) * 0.5f, SH * 0.35f, 520f, 90f), t.Phase == DayPhase.DayOpening ? DayTitle(t.Day, services) : $"Kết ngày {t.Day}", _big);
        }

        GUIStyle _warnMark;

        // Báo lỗi từ lúc tháo đồng hồ ra bàn, không đổi khi Nolan lấy đi (đổi là lộ). Cắm trong khe thì không báo: người chơi biết nó ở đâu.
        static bool WatchLost(ServiceRegistry services)
            => services.TryGet(out WatchTracker watch) && (watch.Location == WatchLocation.OnTable || watch.Location == WatchLocation.NolanHas);

        // Số ngày nằm trên đồng hồ: đồng hồ không ở trên tay thì góc màn hình không còn số ngày (GDD v3.4 §9.1).
        static string DayLabel(TimeManager t, ServiceRegistry services)
        {
            if (WatchLost(services)) return "Mất tín hiệu đồng hồ · ";
            if (services.TryGet(out WatchTracker watch) && !watch.OnWrist) return "";
            bool truth = services.TryGet(out WorldState w) && w.IsSet(StoryFlags.TruthKnown);
            return $"Ngày {t.Day} · {SignalRules.DaysLeft(t.Day, TimeManager.TotalDays, truth)} · ";
        }

        internal static void Paint(Rect r, Color color)
        {
            var prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = prev;
        }

        internal static void Icon(Rect r, string id)
        {
            var t = HybridArt.Get(id);
            if (t) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        }

        GUIStyle _cardTitle, _cardText, _cardNote;
        void OpenCards(float height, string title)
        {
            if (_cardTitle == null)
            {
                _cardTitle = new GUIStyle(_label) { fontSize=24, fontStyle=FontStyle.Bold, normal={textColor=new Color(1,.84f,.51f)} };
                _cardText = new GUIStyle(_label) { fontSize=20, fontStyle=FontStyle.Bold, normal={textColor=new Color(1,.95f,.83f)} };
                _cardNote = new GUIStyle(_label) { fontSize=18, normal={textColor=new Color(.73f,.88f,.83f)} };
            }
            float scale = Mathf.Clamp(Mathf.Min((SW-20f)/650f,(SH-20f)/height,1f),.25f,1.6f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1f)) * Matrix4x4.TRS(new Vector3((SW-650*scale)/2,(SH-height*scale)/2,0),Quaternion.identity,Vector3.one*scale);
            Paint(new Rect(0,0,650,height),new Color(.08f,.18f,.19f,.98f));
            Paint(new Rect(0,0,650,4),new Color(.94f,.68f,.35f));
            GUI.Label(new Rect(22,11,600,38),title,_cardTitle);
        }

        // Bàn mẫu Q01 và hộp điều khiển Q02 của Felix: cùng khung với bàn gia công, nội dung do nhiệm vụ viết.
        GUIStyle _questBody;
        void DrawQuestPanel(CraftMenuState craft)
        {
            if (_questBody == null) _questBody = new GUIStyle(_label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft, normal = { textColor = new Color(1f, .95f, .83f) } };
            var body = new GUIContent(craft.Body);
            float h = _questBody.CalcHeight(body, 600f);
            var prev = GUI.matrix;
            OpenCards(h + 90f, craft.Title);
            GUI.Label(new Rect(25f, 64f, 600f, h + 8f), body, _questBody);
            GUI.matrix = prev;
        }

        void DrawCraftCards(ServiceRegistry services, CraftMenuState craft)
        {
            if (!services.TryGet<Inventory>(out var inv) || !services.TryGet<WorldState>(out var world))
            {
                GUI.Box(new Rect(SW/2-300,80,600,255),craft.Body,_panel);
                return;
            }
            var prev = GUI.matrix;
            OpenCards(116+CraftRules.All.Count*82,"BÀN GIA CÔNG");
            GUI.Label(new Rect(23,48,580,30),"Hợp kim thô có thể dùng   × "+CraftRules.Plates(inv,world),_cardNote);
            for(int i=0;i<CraftRules.All.Count;i++)
            {
                var rec=CraftRules.All[i];
                float y=86+82*i;
                bool needed=CraftRules.IsNeeded(inv,world,rec), ready=needed && CraftRules.HasMaterial(inv,world,rec);
                Paint(new Rect(18,y,614,74),ready?new Color(.16f,.36f,.33f):new Color(.13f,.25f,.26f));
                GUI.Label(new Rect(30,y+18,44,38),"["+(i+1)+"]",_cardTitle);
                Icon(new Rect(72,y+2,70,70),rec.Output);
                GUI.Label(new Rect(156,y+6,300,32),rec.Name,_cardText);
                GUI.Label(new Rect(156,y+37,300,30),rec.Amount+" hợp kim thô    ·    "+rec.Seconds+" giây",_cardNote);
                GUI.Label(new Rect(456,y+18,172,38),!needed?"Đã có":ready?"Sẵn sàng":"Thiếu hợp kim",ready?_cardTitle:_cardNote);
            }
            GUI.matrix=prev;
        }

        static bool Repairing(ServiceRegistry s) => s.TryGet<RepairUiState>(out var r) && r.Visible;

        /// <summary>Vẽ ảnh khung co giãn 9 mảnh; <paramref name="border"/> tính bằng pixel ảnh, <paramref name="scale"/> là tỉ lệ vẽ viền.</summary>
        internal static void Slice(Rect r, string id, float border, float scale)
        {
            var t = HybridArt.Get(id);
            if (t == null) { Paint(r, new Color(.07f, .13f, .14f, .92f)); return; }
            float S(float q) => Mathf.Round(q * UiScale) / UiScale;   // canh đúng điểm ảnh, không hở mép ghép
            r = Rect.MinMaxRect(S(r.x), S(r.y), S(r.xMax), S(r.yMax));
            float b = Mathf.Min(border * scale, Mathf.Min(r.width, r.height) * .5f), u = border / t.width, v = Mathf.Min(border, t.height * .5f) / t.height;
            b = S(b);
            float[] x = { r.x, r.x + b, r.xMax - b, r.xMax }, y = { r.y, r.y + b, r.yMax - b, r.yMax };
            float[] tx = { 0f, u, 1f - u, 1f }, ty = { 1f, 1f - v, v, 0f };
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 3; k++)
                    if (x[i + 1] > x[i] && y[k + 1] > y[k])
                        GUI.DrawTextureWithTexCoords(new Rect(x[i], y[k], x[i + 1] - x[i], y[k + 1] - y[k]), t, new Rect(tx[i], ty[k + 1], tx[i + 1] - tx[i], ty[k] - ty[k + 1]));
        }

        /// <summary>Thanh ngang (nút, bảng tên): giữ hai đầu có hoa văn, chỉ kéo giãn phần giữa.</summary>
        static void Bar(Rect r, string id)
        {
            var t = HybridArt.Get(id);
            if (t == null) { Paint(r, new Color(.07f, .13f, .14f, .92f)); return; }
            float S(float q) => Mathf.Round(q * UiScale) / UiScale;
            const float cap = 84f;   // hết ngôi sao ở mỗi đầu
            float b = S(Mathf.Min(cap * r.height / t.height, r.width * .5f)), u = cap / t.width, x = S(r.x), y = S(r.y), e = S(r.xMax), h = S(r.yMax) - y;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, b, h), t, new Rect(0f, 0f, u, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(x + b, y, e - x - 2f * b, h), t, new Rect(u, 0f, 1f - 2f * u, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(e - b, y, b, h), t, new Rect(1f - u, 0f, u, 1f));
        }

        static readonly Color Cream = new Color(1f, .95f, .83f), InkText = new Color(.29f, .16f, .09f);
        GUIStyle _repTitle, _repCard, _repNum, _repSmall, _repNote;

        void EnsureRepairStyles()
        {
            if (_repTitle != null) return;
            GUIStyle S(int size, TextAnchor a, Color c, bool bold) => new GUIStyle(_label) { fontSize = size, alignment = a, wordWrap = true, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, normal = { textColor = c }, hover = { textColor = c } };
            _repTitle = S(20, TextAnchor.MiddleCenter, Cream, true);
            _repCard = S(17, TextAnchor.MiddleLeft, Color.white, true);
            _repNum = S(22, TextAnchor.MiddleCenter, Color.white, true);
            _repSmall = S(17, TextAnchor.MiddleCenter, Cream, false);
            _repNote = S(20, TextAnchor.MiddleCenter, InkText, true);
        }

        void Colored(Rect r, string text, GUIStyle style, Color c)
        {
            var old = style.normal.textColor;
            style.normal.textColor = style.hover.textColor = c; GUI.Label(r, text, style); style.normal.textColor = style.hover.textColor = old;
        }

        // Màn sửa: cột trái là tên mô-đun, tiến độ T và các việc; phản hồi và dòng phím nằm dưới bảng. Không gì đè lên bảng sửa.
        void DrawRepair(RepairUiState r)
        {
            EnsureRepairStyles();
            const float x = 14f, w = 284f;
            Bar(new Rect(x, 34f, w, 48f), "Prompt");
            GUI.Label(new Rect(x, 34f, w, 47f), r.Title, _repTitle);

            Bar(new Rect(x, 86f, w, 48f), "Progress_Blank");
            var bar = new Rect(x + 52f, 105f, 122f, 11f);
            GUI.Label(new Rect(x + 24f, 86f, 28f, 48f), "T", _repTitle);
            // Vừa xong một việc: thanh chạy dần từ mức cũ lên mức mới, phần vừa thêm màu vàng.
            float since = Time.unscaledTime - r.DoneAt, before = r.Progress - (since < RepairUiState.DoneSeconds ? r.DoneGain : 0f);
            float shown = Mathf.Lerp(before, r.Progress, Mathf.SmoothStep(0f, 1f, (since - .3f) / .9f));
            Paint(bar, new Color(.27f, .15f, .09f));
            if (since < RepairUiState.DoneSeconds) Paint(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(shown / 100f), bar.height), new Color(1f, .84f, .42f));
            Paint(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(before / 100f), bar.height), new Color(.51f, .87f, .79f));
            GUI.Label(new Rect(bar.xMax + 2f, 86f, 88f, 48f), shown.ToString("0.00") + " %", _repSmall);

            float y = 144f;
            for (int i = 0; i < r.Names.Count; i++)
            {
                bool sel = i == r.Selected; var mark = r.Marks[i];
                var card = new Rect(x, y, w, 58f);
                var tint = GUI.color;
                if (mark == RepairUiState.RowMark.Locked && !sel) GUI.color = new Color(.62f, .62f, .66f);
                Bar(card, sel ? "Button_Hover" : "Button_Normal");
                GUI.color = tint;
                var ink = sel ? InkText : mark == RepairUiState.RowMark.Locked ? new Color(.86f, .80f, .72f) : Cream;
                Colored(new Rect(x + 32f, y, 26f, 57f), (i + 1).ToString(), _repNum, ink);
                Colored(new Rect(x + 58f, y, w - 110f, 57f), r.Names[i], _repCard, ink);
                string icon = mark == RepairUiState.RowMark.Done ? "Done" : mark == RepairUiState.RowMark.Locked ? "Locked" : sel ? "Working" : null;
                if (icon != null) Icon(new Rect(x + w - 48f, y + 12f, 34f, 34f), icon);
                y += 62f;
            }

            // Lý do khóa của việc đang chọn, rồi gợi ý ba bậc.
            bool locked = r.Selected < r.Marks.Count && r.Marks[r.Selected] == RepairUiState.RowMark.Locked;
            y = SideNote(!string.IsNullOrEmpty(r.HintLadder) ? r.HintLadder : locked ? r.Detail : r.Need, x, y, w);
            SideNote(r.SideNote, x, y, w);

            float left = RepairUiState.BoardLeft, width = SW - RepairUiState.BoardRightMargin - left;
            // Phản hồi hiện vài giây rồi nhường lại cho dòng hướng dẫn của bước đang làm.
            bool talking = !string.IsNullOrEmpty(r.Feedback) && Time.unscaledTime < r.FeedbackUntil, bad = talking && r.FeedbackBad;
            string line = talking ? r.Feedback : r.Guide;
            if (!string.IsNullOrEmpty(line))
            {
                string said = PlayerText.Names(line);
                var text = new GUIContent(said);
                float fw = Mathf.Min(_repNote.CalcSize(text).x + 70f, width), fh = Mathf.Max(42f, _repNote.CalcHeight(text, fw - 60f) + 16f);
                var box = new Rect(left + (width - fw) * .5f, SH - 24f - fh, fw, fh);
                if (bad) Bar(box, "Button_Normal"); else Slice(box, "Panel", 48f, .35f);
                Colored(new Rect(box.x + 30f, box.y, fw - 60f, fh - 1f), said, _repNote, bad ? new Color(1f, .87f, .70f) : InkText);
            }
            DrawRepairDone(r, left + width * .5f, (RepairUiState.BoardTop + RepairUiState.BoardBottom) * .5f);
        }

        /// <summary>Ô ghi chú tối ở cột trái; trả về mép dưới để ô sau xếp tiếp.</summary>
        float SideNote(string text, float x, float y, float w)
        {
            if (string.IsNullOrEmpty(text)) return y;
            var note = new GUIContent(PlayerText.Names(text));
            _repSmall.alignment = TextAnchor.UpperLeft;
            float h = _repSmall.CalcHeight(note, w - 40f);
            Slice(new Rect(x, y + 4f, w, h + 34f), "Panel_Dark", 48f, .5f);
            GUI.Label(new Rect(x + 20f, y + 21f, w - 40f, h + 4f), note, _repSmall);
            _repSmall.alignment = TextAnchor.MiddleCenter;
            return y + h + 40f;
        }

        /// <summary>Vừa xong một việc: bảng "HOÀN TẤT" bật lên giữa bảng sửa, tia vàng tỏa ra rồi mờ dần. Không chặn thao tác.</summary>
        void DrawRepairDone(RepairUiState r, float cx, float cy)
        {
            float t = Time.unscaledTime - r.DoneAt;
            if (t < 0f || t > RepairUiState.DoneSeconds) return;
            float alpha = Mathf.Clamp01((RepairUiState.DoneSeconds - t) / .5f), pop = Mathf.Clamp01(t / .25f);
            float scale = pop < 1f ? Mathf.Lerp(.6f, 1.08f, pop) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((t - .25f) / .15f));
            var tint = GUI.color; var matrix = GUI.matrix;
            var center = new Vector2(cx, cy);

            float fly = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 1.1f), 3f);
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f, far = 120f + 190f * fly * (i % 2 == 0 ? 1f : .72f), size = (i % 3 == 0 ? 24f : 16f) * (1f - .45f * fly);
                var at = center + new Vector2(Mathf.Cos(a) * far * 1.25f, Mathf.Sin(a) * far * .72f);
                var spark = i % 2 == 0 ? new Color(1f, .80f, .34f) : new Color(.93f, .47f, .24f);
                spark.a = Mathf.Clamp01(1.5f - t);
                if (spark.a > 0f) Paint(new Rect(at.x - size * .5f, at.y - size * .5f, size, size), spark);
            }

            GUI.matrix = matrix * Matrix4x4.TRS(center, Quaternion.identity, new Vector3(scale, scale, 1f)) * Matrix4x4.Translate(-center);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            var box = new Rect(cx - 190f, cy - 72f, 380f, 144f);
            Slice(box, "Panel", 48f, .7f);
            Icon(new Rect(box.x + 28f, cy - 32f, 64f, 64f), "Done");
            var text = new Rect(box.x + 100f, box.y + 24f, box.width - 124f, 32f);
            Colored(text, "HOÀN TẤT", _repTitle, new Color(.18f, .45f, .29f));
            GUI.Label(new Rect(text.x, text.y + 32f, text.width, 32f), r.DoneTitle, _repNote);
            Colored(new Rect(text.x, text.y + 64f, text.width, 30f), "Tiến độ +" + r.DoneGain.ToString("0.##") + " %", _repSmall, InkText);
            GUI.color = tint; GUI.matrix = matrix;
        }

        void DrawDialogue(DialogueState d)
        {
            string body = DialogueFrame.StripLeadingName(d.Text, d.Speaker);
            var choices = d.CanClose ? null : d.Choices;
            float w = DialogueFrame.Width(880f);
            var frame = new Rect((Screen.width - w) * 0.5f, 0f, w, DialogueFrame.Height(w, body, choices, null));
            frame.y = Screen.height - frame.height - 24f * DialogueFrame.Scale;
            if (DialogueFrame.Draw(frame, d.Speaker, body, choices, null, d.Selected)) return;

            var sb = new StringBuilder();
            sb.AppendLine(d.Speaker + ":");
            sb.AppendLine(d.Text + "\n");
            if (!d.CanClose)
                for (int i = 0; i < d.Choices.Count; i++) sb.AppendLine((i == d.Selected ? "> " : "  ") + $"{i + 1}. {d.Choices[i]}");
            var r = new Rect(Screen.width * 0.5f - 360f, Screen.height - 330f, 720f, 300f);
            GUI.Box(r, sb.ToString(), _panel);
        }

        /// <summary>Hộp thông báo giữa dưới màn hình, co theo chữ. Trả về mép trên để xếp hộp kế tiếp lên trên.</summary>
        float NoticeBox(string text, float bottom, bool warn)
        {
            var content = new GUIContent(text);
            var style = warn ? _warn : _box;
            float w = Mathf.Min(SW - 40f, Mathf.Max(360f, style.CalcSize(content).x + 40f));
            float h = Mathf.Max(46f, style.CalcHeight(content, w));
            var r = new Rect((SW - w) * 0.5f, bottom - h, w, h);
            GUI.Box(r, content, style);
            return r.y - 6f;
        }

        /// <summary>Việc đang khóa: tên việc, dưới là hình ổ khóa đóng và điều cần làm.</summary>
        float LockedBox(string title, string need, float bottom)
        {
            const float icon = 30f, pad = 18f;
            var a = new GUIContent(title); var b = new GUIContent(need);
            float w = Mathf.Min(SW - 40f, Mathf.Max(360f, Mathf.Max(_label.CalcSize(a).x, _label.CalcSize(b).x + icon + 10f) + pad * 2f + 8f));
            _needText.alignment = TextAnchor.MiddleLeft;
            float inner = w - pad * 2f - icon - 10f, nh = Mathf.Max(icon + 2f, _needText.CalcHeight(b, inner)), h = 34f + nh + 16f;
            var r = new Rect((SW - w) * .5f, bottom - h, w, h);
            GUI.Box(r, GUIContent.none, _box);
            _needText.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(r.x + pad, r.y + 6f, w - pad * 2f, 30f), a, _needText);
            _needText.alignment = TextAnchor.MiddleLeft;
            float used = Mathf.Min(inner, _label.CalcSize(b).x + 6f), x = r.x + (w - used - icon - 10f) * .5f;
            Icon(new Rect(x, r.y + 38f + (nh - icon) * .5f, icon, icon), "Locked");
            GUI.Label(new Rect(x + icon + 10f, r.y + 38f, used, nh), b, _needText);
            return r.y - 6f;
        }

        /// <summary>Nút bánh răng mở bảng tạm dừng và cài đặt; chuột đang khóa để xoay góc nhìn nên ghi rõ phím. Bấm C thì chuột hiện ra và nút sáng lên.</summary>
        void DrawGear(MenuButtons buttons)
        {
            if (_gear == null) _gear = Resources.Load<Texture2D>("UI/Gear");
            bool free = Cursor.lockState != CursorLockMode.Locked;   // chuột đang hiện: bấm được
            var r = new Rect(14f, 10f, 46f, 46f);
            var text = new GUIContent(free ? "Bấm để mở cài đặt\nC: ẩn chuột" : "Esc: Cài đặt\nC: hiện chuột");
            var plate = new Rect(r.x - 6f, r.y - 4f, r.width + 24f + _gearKey.CalcSize(text).x, r.height + 8f);
            Paint(plate, free ? new Color(.16f, .36f, .33f, .95f) : new Color(.07f, .13f, .14f, .6f));
            if (_gear != null) GUI.DrawTexture(r, _gear, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.xMax + 9f, plate.y, plate.width, plate.height), text, _gearKey);
            buttons.Add(new Rect(plate.x * UiScale, plate.y * UiScale, plate.width * UiScale, plate.height * UiScale), 0);
        }

        Texture2D _gear;
        GUIStyle _needText, _gearKey;

        void DrawPortal(PortalMenuState m)
        {
            float w = 560f, h = 60f + m.Entries.Count * 34f;
            var r = new Rect((SW - w) * 0.5f, SH * 0.3f, w, h);
            GUI.Box(r, GUIContent.none, _box);
            GUI.Label(new Rect(r.x + 20f, r.y + 6f, w - 40f, 30f), "Bạn muốn đến đâu? Bấm phím số để chọn.", _needText);
            var goals = GameContext.Services != null && GameContext.Services.TryGet(out WorldState gw) && GameContext.Services.TryGet(out KnowledgeState gk) && !InspectRules.IsActive(gw)
                ? DailyGoals.Open(gw, gk, GameContext.Services.TryGet(out Inventory gi) ? gi : null) : null;
            for (int i = 0; i < m.Entries.Count; i++)
            {
                var e = m.Entries[i];
                GUI.Label(new Rect(r.x + 20f, r.y + 40f + i * 34f, w - 40f, 30f), $"{i + 1}. {e.Name}" + (e.Open ? (goals != null && goals.Exists(g => g.Area == e.AreaId) ? "  (có nhiệm vụ ở đây)" : "") : $"  —  {e.Reason}"), _label);
                if (!e.Open) Icon(new Rect(r.xMax - 46f, r.y + 40f + i * 34f, 28f, 28f), "Locked");
            }
            if (!string.IsNullOrEmpty(m.Feedback) && Time.unscaledTime < m.FeedbackUntil)
                GUI.Box(new Rect(r.x, r.yMax + 38f, w, 40f), m.Feedback, _box);
        }

        void DrawRest(RestPromptState p, TimeManager t)
        {
            var r = new Rect((SW - 640f) * 0.5f, SH * 0.3f, 640f, 150f);
            int sec = t != null ? Mathf.CeilToInt(t.PhaseRemaining) : 0;
            GUI.Box(r, p.Message + $"\nCòn lại {sec / 60:00}:{sec % 60:00}\n\n[Esc/N] Tiếp tục sửa chữa (mặc định)    [Y] Từ bỏ hành trình", _box);
        }

        static string DayTitle(int day, ServiceRegistry services)
        {
            string title = services.TryGet(out DayEventCatalog cat) && cat.TryGetTitle(day, out var te) ? te.title : SignalRules.DayName(day);
            bool truth = services.TryGet(out WorldState w) && w.IsSet(StoryFlags.TruthKnown);
            return title + "\n" + SignalRules.DaysLeft(day, TimeManager.TotalDays, truth);
        }

        GUIStyle _clock, _clockSmall, _big, _warn;

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        void EnsureStyles()
        {
            if (_box != null) return;
            // Chữ thông báo cỡ 20 (trên màn chuẩn 720p, phóng theo màn thật).
            var panelBg = Solid(new Color(0.07f, 0.13f, 0.14f, 0.88f));
            _box = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter, wordWrap = true, padding = new RectOffset(16, 16, 8, 8), normal = { background = panelBg, textColor = new Color(1f, 0.96f, 0.86f) } };
            _warn = new GUIStyle(_box) { normal = { background = Solid(new Color(0.36f, 0.16f, 0.08f, 0.92f)), textColor = new Color(1f, 0.93f, 0.78f) } };
            _toast = new GUIStyle(_box) { wordWrap = true, padding = new RectOffset(14, 14, 8, 8) };
            _tutorial = new GUIStyle(_box) { fontSize = 22, wordWrap = true, padding = new RectOffset(16, 16, 10, 10) };
            _panel = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.UpperLeft, padding = new RectOffset(18, 18, 14, 14), wordWrap = true, normal = { background = panelBg, textColor = new Color(1f, 0.96f, 0.86f) } };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 20, normal = { textColor = Color.white } };
            _needText = new GUIStyle(_label) { wordWrap = true, normal = { textColor = new Color(1f, 0.96f, 0.86f) }, hover = { textColor = new Color(1f, 0.96f, 0.86f) } };
            _gearKey = new GUIStyle(_label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _clockSmall = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleRight, wordWrap = true, normal = { textColor = new Color(1f, 0.95f, 0.75f) } };
            _clock = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, normal = { textColor = Color.white } };
            _big = new GUIStyle(GUI.skin.box) { fontSize = 30, alignment = TextAnchor.MiddleCenter, normal = { background = panelBg, textColor = Color.white } };
        }
    }
}
