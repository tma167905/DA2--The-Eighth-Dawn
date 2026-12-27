using SevenDays.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.TimeSystem
{
    /// <summary>
    /// Nối TimeManager với game: tiến đồng hồ theo GameState (1×/0×), chuyển sự kiện ra EventBus,
    /// giữ lớp phủ Cutscene khi mở ngày/kết ngày. Phím tạm: Space/Enter bỏ qua mở ngày (tự mờ sau 3 s) và sang ngày mới.
    /// UI thật (màn mở ngày, tổng kết ngày) làm ở GĐ6 (Docs/14).
    /// </summary>
    public sealed class TimeDriver : MonoBehaviour
    {
        const float OpeningSeconds = 3f;

        TimeManager _time;
        GameStateStack _state;
        EventBus _bus;
        WorldState _world;
        TutorialSettings _tut;
        WatchTracker _watch;
        bool _overlay;
        float _openingTimer;
        bool _expiredSent;

        void Start()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _time) || !s.TryGet(out _state)) { Debug.LogError("[TimeDriver] Thiếu TimeManager/GameStateStack.", this); enabled = false; return; }
            s.TryGet(out _bus); s.TryGet(out _world); s.TryGet(out _tut); s.TryGet(out _watch);
            _time.PhaseChanged += OnPhaseChanged;
            _time.Warning += OnWarning;
            SyncOverlay();
        }

        void OnDestroy()
        {
            if (_time == null) return;
            _time.PhaseChanged -= OnPhaseChanged;
            _time.Warning -= OnWarning;
        }

        void OnPhaseChanged(DayPhase prev, DayPhase now)
        {
            _openingTimer = 0f;
            _bus?.Publish(new DayPhaseChanged(_time.Day, prev, now));
            if (now == DayPhase.Expired && !_expiredSent) { _expiredSent = true; _bus?.Publish(new TimeExpired()); }
        }

        // Tutorial cũ hoặc đoạn mở đầu (GDD v3.4 §6): giữ màn mở ngày, người chơi vẫn đi lại, đồng hồ chưa chạy.
        bool TutorialActive => _world != null && (TutorialRules.IsActive(_tut, _time, _world) || PrologueRules.IsActive(_watch != null && _watch.TrapEnabled, _time, _world));

        void OnWarning(DayPhase upcoming, float left) => _bus?.Publish(new DayPhaseWarning(upcoming, left));

        void Update()
        {
            if (_time == null) return;
            SyncOverlay();

            var kb = Keyboard.current;
            bool confirm = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);

            if (_time.Phase == DayPhase.DayOpening && TutorialActive)
            {
                // Tutorial (R05): đồng hồ ngày đêm chưa chạy, người chơi vẫn điều khiển được; xong R05 mới hiện "Ngày đầu tiên".
            }
            else if (_time.Phase == DayPhase.DayOpening)
            {
                _openingTimer += Time.unscaledDeltaTime;
                if (confirm || _openingTimer >= OpeningSeconds) { _time.ConfirmDayOpening(); SyncOverlay(); }
            }
            else if (_time.Phase == DayPhase.DayEnd)
            {
                if (confirm) { _time.AcknowledgeDayEnd(); SyncOverlay(); }
            }
            else
            {
                _time.Tick(Time.deltaTime, GameStateRules.IsClockRunning(_state.Current));
            }
        }

        // Mở ngày / kết ngày / hết giờ cần lớp phủ 0× (đồng hồ, mẻ nền, thao tác dừng).
        void SyncOverlay()
        {
            bool need = (_time.Phase == DayPhase.DayOpening && !TutorialActive) || _time.Phase == DayPhase.DayEnd;
            if (need && !_overlay) _overlay = _state.Push(GameState.Cutscene);
            else if (!need && _overlay) _overlay = !_state.Remove(GameState.Cutscene);
        }
    }
}
