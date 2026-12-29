using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Điều phối đối chất, khởi động và bốn kết thúc (GDD v3.4 §9.3–9.6). Luật nằm ở <see cref="EndingRules"/>; lớp này chỉ chuyển trạng thái,
    /// lật trang và nhập phím. Kết thúc đặt GameState.Ended nên không hệ thống nào chen vào được nữa.
    /// </summary>
    public sealed class StoryDirector : MonoBehaviour
    {
        enum Mode { None, Confront, Launch, Ending, Card, Intro, AfterDiary, Invite, Missed }

        const string KnowledgeKey = KnowledgeProgress.PrefsKey;

        GameStateStack _state; TimeManager _time; WorldState _world; MachineState _machine; WatchTracker _watch;
        PlacementSeed _seed; StoryScreenState _ui; ToastState _toast; StoryCatalog _catalog;
        System.IDisposable _sub;
        readonly StoryPlayer _player = new StoryPlayer();
        Mode _mode;
        EndingId _ending;
        bool _confrontQueued, _afterDiaryQueued, _introPending, _inviteQueued;
        int _openedFrame;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _catalog) || !s.TryGet(out EventBus bus)) { enabled = false; return; }   // chưa có dữ liệu cốt truyện
            s.TryGet(out _state); s.TryGet(out _time); s.TryGet(out _world); s.TryGet(out _machine); s.TryGet(out _watch);
            s.TryGet(out _seed); s.TryGet(out _ui); s.TryGet(out _toast);
            _sub = bus.Subscribe<TimeExpired>(_ => BeginEnding(EndingId.Stranded));
            _subDiary = bus.Subscribe<FlagChanged>(e => { if (e.Value && e.Flag == StoryFlags.DiaryRead && !_world.IsSet(PrologueRules.Done)) _afterDiaryQueued = true; });
            s.Register(this);
            // Lượt mới (GDD v3.4 §6.1): cảnh mở đầu trước khi được điều khiển. Chờ khu đầu tiên nạp xong mới phát.
            _introPending = PrologueRules.IsActive(true, _time, _world) && !_world.IsSet(PrologueRules.OpeningSeen);
        }

        System.IDisposable _subDiary;

        void OnDestroy() { _sub?.Dispose(); _subDiary?.Dispose(); }

        /// <summary>Câu thoại theo mã.</summary>
        public string Line(string id) => _catalog.Line(id);

        /// <summary>Hiện một câu thoại ngắn ở đầu màn hình.</summary>
        public void Say(string lineId, float seconds = 8f)
        {
            string text = _catalog.Line(lineId);
            if (string.IsNullOrEmpty(text)) return;
            _toast.Text = text; _toast.Until = Time.unscaledTime + seconds;
        }

        // ---------- cổng: rời căn cứ ----------

        public bool WouldLeaveWatchBehind => EndingRules.LeavesWatchBehind(_machine, _watch);

        /// <summary>Gọi khi người chơi chọn đích ở cổng căn cứ. true = đã chuyển sang kết thúc, không dịch chuyển nữa.</summary>
        public bool TryInterceptDeparture()
        {
            if (!WouldLeaveWatchBehind) return false;
            BeginEnding(EndingId.LeftBehind);
            return true;
        }

        // ---------- đối chất ----------

        /// <summary>Đối chất ngay khi người chơi trở lại trạng thái đi lại (khoang sửa chữa đã đóng).</summary>
        public void QueueConfrontation() { if (!_watch.TrapDone) _confrontQueued = true; }

        void BeginConfrontation()
        {
            _confrontQueued = false;
            string id = _world.IsSet(StoryFlags.TruthKnown) ? StoryIds.ConfrontKnown : StoryIds.ConfrontUnaware;
            if (!Play(id) || !_state.Push(GameState.Dialogue)) { FinishConfrontation(); return; }
            _mode = Mode.Confront;
        }

        void FinishConfrontation()
        {
            _world.Set(StoryFlags.TrapDone);
            _watch.ReturnToWrist();
            CloseOverlay();
        }

        // ---------- mở đầu (GDD v3.4 §6) ----------

        void BeginIntro()
        {
            _introPending = false;
            // Có thể vừa nạp save (menu "Tiếp tục"): chỉ phát khi vẫn là lượt mới.
            if (!PrologueRules.IsActive(true, _time, _world) || _world.IsSet(PrologueRules.OpeningSeen)) return;
            if (!Play(StoryIds.Opening) || !_state.Push(GameState.Dialogue)) { FinishIntro(); return; }
            _ui.Fullscreen = true;
            _mode = Mode.Intro;
        }

        void FinishIntro()
        {
            _world.Set(PrologueRules.OpeningSeen);
            CloseOverlay();
            Say(StoryIds.NolanIntro, 10f);
        }

        void BeginAfterDiary()
        {
            _afterDiaryQueued = false;
            if (!Play(StoryIds.AfterDiary) || !_state.Push(GameState.Dialogue)) { FinishAfterDiary(); return; }
            _mode = Mode.AfterDiary;
        }

        // ---------- sau khi lắp lõi: Nolan nhờ rời căn cứ ----------

        /// <summary>Phát đoạn Nolan nhờ sang khu định cư ngay khi người chơi trở lại trạng thái đi lại.</summary>
        public void QueueInvite() => _inviteQueued = true;

        void BeginInvite()
        {
            _inviteQueued = false;
            if (_watch.Location != WatchLocation.NolanHas || !Play(StoryIds.Invite)) return;
            if (!_state.Push(GameState.Dialogue)) { _ui.Clear(); return; }
            _mode = Mode.Invite;
        }

        /// <summary>Xong đoạn sau nhật ký thì màn "Ngày đầu tiên / Còn 7 ngày" hiện và đồng hồ bắt đầu chạy.</summary>
        void FinishAfterDiary()
        {
            _world.Set(PrologueRules.Done);
            CloseOverlay();
        }

                /// <summary>Bỏ qua đoạn mở đầu (phím DEV và kiểm thử tự động): coi như đã xem cảnh đầu và đọc nhật ký.</summary>
        public void SkipPrologue()
        {
            // Bật Done trước DiaryRead: nếu không, cờ nhật ký sẽ xếp hàng đoạn sau nhật ký.
            _world.Set(PrologueRules.Done); _world.Set(PrologueRules.OpeningSeen); _world.Set(StoryFlags.DiaryRead);
            _introPending = false; _afterDiaryQueued = false;
            if (_mode == Mode.Intro || _mode == Mode.AfterDiary) CloseOverlay();
        }

                // ---------- khởi động ----------

        public LaunchStatus CheckLaunch(out string reason) => EndingRules.Launch(_machine, _watch, out reason);

        /// <summary>Gạt cần khởi động: lần đầu Nolan chắn lại (đối chất), sau đó mở bảng chọn.</summary>
        public void RequestLaunch()
        {
            if (_mode != Mode.None || CheckLaunch(out _) == LaunchStatus.Locked) return;
            if (!_watch.TrapDone) { BeginConfrontation(); return; }

            if (!_state.Push(GameState.Dialogue)) return;
            _ui.Clear();
            _ui.Heading = CheckLaunch(out _) == LaunchStatus.Safe ? "T = 100 %" : $"T chưa đủ · cơ hội {EndingRules.GamblePermille / 10f:0.0} %, chỉ một lần";
            _ui.Body = _catalog.Line(StoryIds.LaunchAsk);
            _ui.Choices.Add("Đi một mình");
            if (_world.IsSet(StoryFlags.TruthKnown)) _ui.Choices.Add("“Lên đi, Nolan.”");
            _ui.Hint = "[Esc] Chưa khởi động";
            _ui.Visible = true;
            _openedFrame = Time.frameCount;
            _mode = Mode.Launch;
        }

        void Launch(bool withNolan)
        {
            var status = CheckLaunch(out _);
            CloseOverlay();
            BeginEnding(EndingRules.Resolve(status, EndingRules.GambleSucceeds(_seed.Value), withNolan, _world.IsSet(StoryFlags.TruthKnown)));
        }

        // ---------- kết thúc ----------

        public void BeginEnding(EndingId id)
        {
            if (id == EndingId.None || _ending != EndingId.None) return;
            _ending = id;   // chặn gọi lại trước khi ghi
            if (GameContext.Services.TryGet(out SaveSystem.SaveService save)) save.RecordEnding(id);
            PlayEnding(id);
        }

        /// <summary>Tiếp tục một lượt đã kết thúc: phát lại kết thúc đã ghi, không ghi lại.</summary>
        public void ResumeEnding(EndingId id)
        {
            if (id == EndingId.None || _ending != EndingId.None) return;
            _ending = id;
            PlayEnding(id);
        }

        void PlayEnding(EndingId id)
        {
            _confrontQueued = false; _inviteQueued = false;
            _state.SetBase(GameState.Ended);
            _mode = Mode.Ending;
            if (!Play(EndingRules.Code(id))) ShowCard();
        }

        /// <summary>Sau kết thúc "Bị bỏ lại": các dấu hiệu đã thấy hiện tên, bỏ lỡ thì "???" (GDD v3.4 §9.5).</summary>
        void ShowMissed()
        {
            _ui.Clear();
            _ui.Fullscreen = true;
            _ui.Heading = _catalog.Line(StoryIds.MissedHeading);
            _ui.Body = string.Join("\n", MissedSigns.Lines(_world));
            _ui.Hint = StoryPlayer.NextHint;
            _ui.Visible = true;
            _openedFrame = Time.frameCount;
            _mode = Mode.Missed;
        }

                void ShowCard()
        {
            var progress = new KnowledgeProgress(PlayerPrefs.GetInt(KnowledgeKey, 0));
            bool practice = _world.IsSet(StoryFlags.Practice);   // chế độ thử không mở Tri thức
            bool isNew = !practice && progress.Unlock(_ending);
            if (isNew) { PlayerPrefs.SetInt(KnowledgeKey, progress.Mask); PlayerPrefs.Save(); }
            _catalog.TryGetCard(EndingRules.Code(_ending), out var card);

            _ui.Clear();
            _ui.Fullscreen = true; _ui.Dawn = true;
            _ui.Heading = (isNew ? "+1 Tri thức\n" : "Tri thức\n") + card.title;
            _ui.Body = card.body;
            _ui.Footer = _catalog.Line(StoryIds.CardFooter) + (practice ? "" : $"\nTri thức {progress.Count}/{KnowledgeProgress.Total}");
            _ui.Hint = "Bấm Enter để về màn hình chính";
            _ui.Visible = true;
            _openedFrame = Time.frameCount;
            _mode = Mode.Card;
        }

        // ---------- vòng lặp ----------

        void Update()
        {
            bool idle = _mode == Mode.None && _state.Current == GameState.Playing;
            if (_introPending && idle && GameContext.Services.TryGet(out IAreaService areas) && !areas.IsTransitioning && !areas.Current.IsEmpty) BeginIntro();
            else if (_afterDiaryQueued && idle) BeginAfterDiary();
            else if (_confrontQueued && idle) BeginConfrontation();
            else if (_inviteQueued && idle) BeginInvite();
            var kb = Keyboard.current;
            if (_mode == Mode.None || kb == null || Time.frameCount == _openedFrame) return;   // phím E vừa mở màn không được lật luôn trang đầu

            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            switch (_mode)
            {
                case Mode.Confront:
                case Mode.Ending:
                case Mode.Intro:
                case Mode.AfterDiary:
                case Mode.Invite:
                case Mode.Missed:
                    if (enter || kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ||
                        Mouse.current?.leftButton.wasPressedThisFrame == true) NextPage();
                    break;
                case Mode.Launch:
                    if (kb.escapeKey.wasPressedThisFrame) CloseOverlay();
                    else if (kb.digit1Key.wasPressedThisFrame) Launch(false);
                    else if (kb.digit2Key.wasPressedThisFrame && _ui.Choices.Count > 1) Launch(true);
                    break;
                case Mode.Card:
                    if (enter || Mouse.current?.leftButton.wasPressedThisFrame == true) SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
                    break;
            }
        }

        bool Play(string sequenceId)
        {
            if (!_catalog.TryGetSequence(sequenceId, out var sequence) || !_player.Begin(sequence, _time.Day, SignalRules.RealDay(_time.Day, TimeManager.TotalDays)))
            {
                Debug.LogError($"[StoryDirector] Thiếu chuỗi '{sequenceId}' trong StoryCatalog. Chạy menu SevenDays/Build/Story.", this);
                return false;
            }
            _ui.Clear();
            _player.Fill(_ui);
            _ui.Fullscreen = _ending != EndingId.None;
            _openedFrame = Time.frameCount;
            return true;
        }

        void NextPage()
        {
            if (_player.Next()) { bool full = _ui.Fullscreen; _player.Fill(_ui); _ui.Fullscreen = full; return; }
            switch (_mode)
            {
                case Mode.Ending when _ending == EndingId.LeftBehind: ShowMissed(); break;
                case Mode.Ending:
                case Mode.Missed: ShowCard(); break;
                case Mode.Intro: FinishIntro(); break;
                case Mode.AfterDiary: FinishAfterDiary(); break;
                case Mode.Invite: CloseOverlay(); break;
                default: FinishConfrontation(); break;
            }
        }

        void CloseOverlay()
        {
            _ui.Clear();
            if (_mode == Mode.Confront || _mode == Mode.Launch || _mode == Mode.Intro || _mode == Mode.AfterDiary || _mode == Mode.Invite) _state.Remove(GameState.Dialogue);
            _mode = Mode.None;
        }
    }
}
