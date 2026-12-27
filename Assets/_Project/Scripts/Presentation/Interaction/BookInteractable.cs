using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Menu;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Giá sách (S6.3, GDD §5.1). E → đọc: đồng hồ dừng (Reading, 0×). Chưa mở khóa: chọn cách nối nguyên lý (bấm chuột hoặc phím 1–3);
    /// sai → phản hồi lý do, thử lại miễn phí; đúng → lưu sách và mở quyển sách lật trang như nhật ký. Đã mở khóa: mở thẳng quyển sách.
    /// </summary>
    public sealed class BookInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] BookDefinition book;
        [SerializeField] string prompt = "E — Đọc sách";
        [SerializeField, Tooltip("Rỗng = luôn đọc được. Dùng cho đồ nằm trong kho khóa.")] FlagId requiredFlag;
        [SerializeField] string lockedReason = "";

        KnowledgeState _know;
        GameStateStack _state;
        BookReadState _ui;
        EventBus _bus;
        SevenDays.Presentation.Story.DocumentSession _session;
        bool _open;   // đang ở trang câu hỏi

        public string BookCode => book != null ? book.Id : "";
        public string Prompt => book != null ? "E — Đọc " + book.Title : prompt;
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _know); s.TryGet(out _state); s.TryGet(out _ui); s.TryGet(out _bus);
            if (_state != null && s.TryGet(out DocumentState page) && s.TryGet(out ToastState toast) && s.TryGet(out WorldState world))
                _session = new SevenDays.Presentation.Story.DocumentSession(_state, page, toast, world);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (book == null || book.Document == null || _know == null || _ui == null || _session == null) { reason = "Sách chưa sẵn sàng."; return false; }
            if (!requiredFlag.IsEmpty && (GameContext.Services == null || !GameContext.Services.TryGet(out WorldState w) || !w.IsSet(requiredFlag)))
            { reason = string.IsNullOrEmpty(lockedReason) ? "Chưa tới được." : lockedReason; return false; }
            return true;
        }

        public void Interact()
        {
            if (_open || !CanInteract(out _) || _session.IsOpen) return;
            if (_know.HasBook(book.BookId)) { _session.Open(book.Document); return; }
            _ui.Book = book;
            _ui.Feedback = string.Empty;
            _ui.Visible = true;
            _state.Push(GameState.Reading);
            _open = true;
        }

        void Update()
        {
            if (_session != null && _session.IsOpen) { _session.Tick(); return; }
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }

            int pick = MenuInput.Digit(kb, book.Options.Length);
            if (pick < 0) pick = MenuInput.Click(_ui.Buttons);
            if (pick < 0) return;
            if (pick != book.CorrectIndex) { _ui.Feedback = book.WrongFeedback(pick); return; }   // thử lại miễn phí
            _know.UnlockBook(book.BookId);
            _bus?.Publish(new BookRead(book.BookId));
            Close();
            _session.Open(book.Document);
        }

        void Close()
        {
            _open = false;
            _ui.Visible = false;
            _state.Remove(GameState.Reading);
        }

        void OnDisable() { _session?.Close(); if (_open && _state != null) Close(); }
    }
}
