using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>
    /// Cổng dịch chuyển (S5.4, GDD §3.1): E → chọn đích bằng phím 1–3, Esc hủy. Đi thẳng giữa hai khu bất kỳ, không cần về căn cứ.
    /// Hiệu ứng ≥ 3 s, che lúc nạp, không tính vào đồng hồ. Chưa có câu đố ký hiệu/vòng quay (Q08, ký hiệu ◇–△–□) — GĐ6;
    /// ở đây chỉ kiểm cờ mở khóa qua <see cref="PortalRules"/>.
    /// </summary>
    public sealed class PortalInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] float travelEffectSeconds = 3f;

        static readonly string[] LostDestinations = { "Khu kỹ thuật", "Vùng dị thường" };

        IAreaService _areas;
        WorldState _world;
        GameStateStack _state;
        PortalMenuState _menu;
        TimeManager _time;
        TutorialSettings _tut;
        Story.StoryDirector _story;
        bool _open;

        public string Prompt => "E — Bắt đầu dịch chuyển";
        public Vector3 FocusPoint => transform.position;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null) return;
            s.TryGet(out _areas); s.TryGet(out _world); s.TryGet(out _state); s.TryGet(out _menu); s.TryGet(out _time); s.TryGet(out _tut);
        }

        public bool CanInteract(out string reason)
        {
            reason = string.Empty;
            if (_areas == null || _world == null || _menu == null) { reason = "Cổng chưa sẵn sàng."; return false; }
            if (_time != null && TutorialRules.IsActive(_tut, _time, _world)) { reason = "Cần tháo lõi cũ trong quả cầu năng lượng."; return false; }
            if (_areas.IsTransitioning) { reason = "Đang dịch chuyển."; return false; }
            return PortalRules.CanDepartFrom(_areas.CurrentDefinition, _world, out reason);
        }

        public void Interact()
        {
            if (_open || !CanInteract(out _)) return;
            GameContext.Services.TryGet(out _story);   // đăng ký ở Start nên tra lúc dùng; null khi chưa có dữ liệu cốt truyện
            _menu.Entries.Clear();
            foreach (var a in _areas.Areas)
            {
                if (a == null || a.AreaId == _areas.Current) continue;
                bool open = PortalRules.IsDestinationOpen(a, _world, out var why);
                _menu.Entries.Add(new PortalMenuState.Entry { AreaId = a.Id, Name = a.DisplayName, Open = open, Reason = why });
            }
            // Bản GDD v3.4 chỉ còn hai khu; đích cũ vẫn hiện trên vòng nhưng không bắt được tín hiệu (§10.1).
            foreach (var lost in LostDestinations)
                _menu.Entries.Add(new PortalMenuState.Entry { AreaId = "", Name = lost, Open = false, Reason = "Mất tín hiệu" });
            _menu.Visible = true;
            _state.Push(GameState.Reading);   // 0× khi chọn đích
            if (LeavingBase && _story.WouldLeaveWatchBehind) _story.Say(StoryIds.GateForgot);
            _open = true;
        }

        bool LeavingBase => _story != null && _areas.CurrentDefinition != null && _areas.CurrentDefinition.IsHub;

        // Bước vào giữa vòng cổng = dùng cổng (người chơi không cần biết phải bấm E). Bị khóa thì báo rõ lý do.
        Transform _player;
        bool _armed;   // chỉ bật sau khi nhân vật đã ra xa cổng (tới khu mới thường đứng ngay cạnh cổng)
        const float StepInRadius = 1.1f, RearmRadius = 2.6f;

        void CheckStepIn()
        {
            if (_player == null)
            {
                var pc = FindFirstObjectByType<SevenDays.Presentation.Player.PlayerController>();
                if (pc == null) return;
                _player = pc.BodyTransform;
            }
            Vector3 d = _player.position - transform.position; d.y = 0f;
            float dist = d.magnitude;
            if (dist > RearmRadius) { _armed = true; return; }
            if (!_armed || dist > StepInRadius || _state == null || _state.Current != GameState.Playing) return;
            // chỉ khi người chơi tự đi vào (có bấm phím di chuyển), không phải khi bị đặt vào chỗ đó
            if (GameContext.Services == null || !GameContext.Services.TryGet(out IGameInput input) || input.Move.sqrMagnitude < 0.01f) return;
            _armed = false;
            if (CanInteract(out var reason)) { Interact(); return; }
            if (GameContext.Services != null && GameContext.Services.TryGet(out InteractionPromptState prompt))
            {
                prompt.Feedback = reason;
                prompt.FeedbackUntil = Time.unscaledTime + 4f;
            }
        }

        void Update()
        {
            if (!_open) { CheckStepIn(); return; }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int i = 0; i < _menu.Entries.Count && i < keys.Length; i++)
            {
                if (!kb[keys[i]].wasPressedThisFrame) continue;
                var e = _menu.Entries[i];
                if (!e.Open) { _menu.Feedback = e.Reason; _menu.FeedbackUntil = Time.unscaledTime + 2.5f; return; }
                string id = e.AreaId;
                Close();
                if (LeavingBase && _story.TryInterceptDeparture()) return;   // bỏ quên đồng hồ: kết thúc "Bị bỏ lại"
                _areas.GoTo(new AreaId(id), null, travelEffectSeconds);
                return;
            }
        }

        void Close()
        {
            _open = false;
            _menu.Visible = false;
            _state.Remove(GameState.Reading);
        }
    }
}
