using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.TimeSystem
{
    /// <summary>
    /// DayEventManager tối thiểu (S6.5): khi bắt đầu ban ngày của một ngày, hiện sự kiện sáng của ngày đó đúng một lần
    /// (cờ <c>DayEvent_&lt;id&gt;</c>, nên Continue/Load không lặp). Không chặn hành động, không tạo khóa.
    /// </summary>
    public sealed class DayEventManager : MonoBehaviour
    {
        const float ToastSeconds = 8f;
        System.IDisposable _sub;
        DayEventCatalog _catalog;
        WorldState _world;
        ToastState _toast;
        bool _ready;

        void Update()
        {
            if (_ready) return;
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _world) || !s.TryGet(out _toast) || !s.TryGet(out EventBus bus)) return;
            s.TryGet(out _catalog);
            _sub = bus.Subscribe<DayPhaseChanged>(OnPhase);
            _ready = true;
        }

        void OnPhase(DayPhaseChanged e)
        {
            if (e.Current != DayPhase.Day) return;
            if (DayEventLogic.TryTrigger(_catalog, _world, e.Day, out var ev))
            {
                _toast.Text = $"{ev.speaker}: {ev.text}";
                _toast.Until = Time.unscaledTime + ToastSeconds;
            }
        }

        void OnDestroy() => _sub?.Dispose();
    }
}
