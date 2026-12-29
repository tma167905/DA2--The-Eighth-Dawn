using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Menu
{
    /// <summary>
    /// Mở/đóng túi đồ (Tab) và đồng hồ (Q) — S6.2. Mở = GameState.Reading (đồng hồ game 0×, GDD §2.3).
    /// Chỉ mở từ trạng thái Playing; Esc đóng; Tab/Q chuyển nhau khi đang mở. Đồng hồ có bốn thẻ (phím 1–4, ←/→ hoặc bấm chuột);
    /// túi đồ chọn dòng bằng ↑/↓ hoặc chuột, nhật ký và sách đã có thì mở lại được ngay trong túi.
    /// Sách do nhân vật khác đưa trong lúc nói chuyện thì tự mở ra khi nói xong.
    /// </summary>
    public sealed class BagWatchController : MonoBehaviour
    {
        IGameInput _input;
        GameStateStack _state;
        BagWatchState _menu;
        WatchTracker _watch; WorldState _world; StoryCatalog _story; ToastState _toast;
        Inventory _inventory; SevenDays.Presentation.Story.DocumentSession _document;
        KnowledgeState _know; DialogueState _talk; System.IDisposable _flags;
        DocumentDefinition _handed;   // sách vừa được đưa, đang chờ nói chuyện xong
        bool _pushed;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _input) || !s.TryGet(out _state) || !s.TryGet(out _menu)) { enabled = false; return; }
            s.TryGet(out _watch); s.TryGet(out _world); s.TryGet(out _story); s.TryGet(out _toast);
            s.TryGet(out _inventory); s.TryGet(out _know); s.TryGet(out _talk);
            if (s.TryGet(out EventBus bus)) _flags = bus.Subscribe<FlagChanged>(OnFlag);
            if (_world != null && _toast != null && s.TryGet(out DocumentState page)) _document = new SevenDays.Presentation.Story.DocumentSession(_state, page, _toast, _world);
        }

        void Update()
        {
            if (_watch != null && !_watch.OnWrist) _menu.Tab = WatchTab.Signal;   // nhận lại đồng hồ thì nó đang mở sẵn thẻ Tín hiệu (GDD v3.4 §9.1)
            if (_document != null && _document.IsOpen) { _document.Tick(); return; }
            if (_menu.Mode == BagWatchMode.None)
            {
                if (_state.Current != GameState.Playing) return;
                SyncGoals();
                if (_handed != null) { var given = _handed; _handed = null; _document?.Open(given); return; }
                if (_input.InventoryPressed) Open(BagWatchMode.Bag);
                else if (_input.WatchPressed && WatchAtHand()) Open(BagWatchMode.Watch);
                return;
            }

            // Một hệ thống khác (cổng/nghỉ/thoại...) chiếm trạng thái → tự đóng, không tranh quyền.
            if (_state.Current != GameState.Reading) { Close(); return; }

            if (_input.CancelPressed) Close();
            else if (_input.InventoryPressed) Switch(BagWatchMode.Bag);
            else if (_input.WatchPressed && WatchAtHand()) Switch(BagWatchMode.Watch);
            else if (Keyboard.current == null) return;
            else if (_menu.Mode == BagWatchMode.Watch) TickTabs(Keyboard.current);
            else TickBag(Keyboard.current);
            if (_menu.Mode == BagWatchMode.None) Close();
        }

        float _nextGoals;
        /// <summary>Ghi số thứ tự cho nhiệm vụ vừa hiện ra; chờ xong mở đầu và bước kiểm tra ba bộ phận.</summary>
        void SyncGoals()
        {
            if (Time.unscaledTime < _nextGoals || _world == null || _know == null || _state == null || _state.Current != GameState.Playing) return;
            _nextGoals = Time.unscaledTime + 0.2f;
            if (GameContext.Services.TryGet(out TimeManager time) && time.IsRunningPhase && !InspectRules.IsActive(_world)) GoalLog.Sync(_world, DailyGoals.Open(_world, _know, _inventory));
        }

        void OnFlag(FlagChanged e)
        {
            if (!e.Value || _story == null || _talk == null || !_talk.Visible) return;
            foreach (var book in _story.GuideBooks)
                if (book != null && e.Flag == KnowledgeState.BookFlag(new BookId(book.Id))) _handed = book;
        }

        /// <summary>Đồng hồ không ở trên tay thì Q chỉ báo lại, và Casper nhận ra là nó đã mất (GDD v3.4 §9.1).</summary>
        bool WatchAtHand()
        {
            if (_watch == null || _watch.OnWrist) return true;
            _watch.NoticeMissing();
            if (_toast != null && _story != null) { _toast.Text = _story.Line(StoryIds.WatchMissing); _toast.Until = Time.unscaledTime + 4f; }
            return false;
        }

        void Open(BagWatchMode mode)
        {
            _state.Push(GameState.Reading);
            _pushed = true;
            Switch(mode);
        }

        void Switch(BagWatchMode mode)
        {
            _menu.Mode = _menu.Mode == mode ? BagWatchMode.None : mode;
            if (_menu.Mode == BagWatchMode.Watch) ShowTab(_menu.Tab);
            else if (_menu.Mode == BagWatchMode.Bag) FillBag();
        }

        // ---------- đồng hồ ----------

        void TickTabs(Keyboard kb)
        {
            int count = BagWatchState.TabNames.Length, tab = MenuInput.Digit(kb, count);
            if (tab < 0) tab = MenuInput.Click(_menu.Buttons);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) tab = ((int)_menu.Tab + 1) % count;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) tab = ((int)_menu.Tab + count - 1) % count;
            if (tab >= 0 && tab < count) ShowTab((WatchTab)tab);
        }

        /// <summary>Dấu hiệu chỉ tính là đã thấy khi người chơi mở đúng thẻ chứa nó (GDD v3.4 §4.2).</summary>
        void ShowTab(WatchTab tab)
        {
            _menu.Tab = tab;
            if (_world == null) return;
            if (tab == WatchTab.Signal) _world.Set(MissedSigns.SignalSeen);
            if (tab == WatchTab.Machine && _world.IsSet(StoryFlags.R20Done)) _world.Set(StoryFlags.M05LogRead);
        }

        // ---------- túi đồ ----------

        void FillBag()
        {
            _menu.Rows.Clear();
            if (_document != null && _story != null && _story.Diary != null && _world.IsSet(StoryFlags.DiaryRead)) _menu.Rows.Add(new BagRow(_story.Diary));
            if (_document != null && _story != null)
                foreach (var page in _story.LoosePages) if (page != null && _world.IsSet(new FlagId(page.ReadFlag))) _menu.Rows.Add(new BagRow(page));
            if (_document != null && _story != null && _know != null)
                foreach (var book in _story.GuideBooks) if (book != null && _know.HasBook(new BookId(book.Id))) _menu.Rows.Add(new BagRow(book));
            bool trial = _world != null && AlloyTrial.IsCarrying(_world);   // tấm sai của Felix hiện chung với hợp kim, không lộ là tấm sai
            if (_inventory != null)
                foreach (var stack in _inventory.Stacks())
                {
                    bool join = trial && stack.Item.Value == "MAT01" && string.IsNullOrEmpty(stack.Variant);
                    _menu.Rows.Add(new BagRow(join ? new ItemStack(stack.Item, stack.Amount + 1) : stack));
                    if (join) trial = false;
                }
            if (trial) _menu.Rows.Add(new BagRow(new ItemStack(new ItemId("MAT01"), 1)));
            _menu.Selected = Mathf.Clamp(_menu.Selected, 0, Mathf.Max(0, _menu.Rows.Count - 1));
        }

        void TickBag(Keyboard kb)
        {
            int count = _menu.Rows.Count;
            if (count == 0) return;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) _menu.Selected = (_menu.Selected + count - 1) % count;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) _menu.Selected = (_menu.Selected + 1) % count;
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (wheel != 0f) _menu.Selected = Mathf.Clamp(_menu.Selected + (wheel > 0f ? -1 : 1), 0, count - 1);
            int hit = MenuInput.Click(_menu.Buttons);
            bool open = MenuInput.Enter(kb) || kb.eKey.wasPressedThisFrame;
            if (hit >= 0 && hit < count) { open = _menu.Rows[hit].Document != null; _menu.Selected = hit; }
            if (open && _menu.Rows[_menu.Selected].Document != null) _document.Open(_menu.Rows[_menu.Selected].Document);
        }

        void Close()
        {
            _menu.Mode = BagWatchMode.None;
            if (_pushed) _state.Remove(GameState.Reading);
            _pushed = false;
        }

        void OnDestroy() => _flags?.Dispose();

        void OnDisable() { _document?.Close(); if (_pushed && _state != null) Close(); }
    }
}
