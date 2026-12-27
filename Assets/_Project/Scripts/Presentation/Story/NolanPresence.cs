using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Nolan ở căn cứ (GDD v3.4 §8.3): hồi 1 và 2 ban đêm anh ta vắng mặt; từ hồi 3 (xong R04) luôn ở đó để người chơi hỏi lại được đồng hồ.
    /// Chỉ bật/tắt hình và vùng chạm của chính GameObject này; tính lại từ pha và cờ mỗi khung.
    /// </summary>
    public sealed class NolanPresence : MonoBehaviour
    {
        TimeManager _time; WorldState _world;
        bool _shown = true;

        void Start()
        {
            var s = GameContext.Services;
            if (s != null) { s.TryGet(out _time); s.TryGet(out _world); }
        }

        public static bool IsPresent(DayPhase phase, bool actThree) => actThree || !NpcSchedule.IsNightPoint(phase);

        void Update()
        {
            if (_time == null || _world == null) return;
            bool show = IsPresent(_time.Phase, _world.IsSet(StoryFlags.R04Done));
            if (show == _shown) return;
            _shown = show;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = show;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = show;
        }
    }
}
