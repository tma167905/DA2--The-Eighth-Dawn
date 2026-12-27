using System.Collections;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Các câu thoại ngắn gắn với mốc sửa máy và chuyển khu (GDD v3.4 §4.1, §8.3, §9.1). Không đặt mục tiêu, không chặn hành động.
    /// Câu nào chỉ nói một lần thì giữ bằng cờ "Bark_*" nên nạp lại save không lặp.
    /// </summary>
    public sealed class StoryBarks : MonoBehaviour
    {
        static readonly FlagId BareWristSaid = new FlagId("Bark_BareWrist");
        static readonly FlagId ShedSaid = new FlagId("Bark_Shed");
        static readonly FlagId HurrySaid = new FlagId("Bark_Day3Hurry");
        static readonly string[] ActOne = { "R05", "R17", "R03", "R02" };
        const int HurryBelowUnits = 9000;   // T dưới 90 %

        StoryDirector _story; WorldState _world; WatchTracker _watch; IAreaService _areas; TimeManager _time; MachineState _machine;
        System.IDisposable[] _subs;
        int _cheers;

        void Update()
        {
            if (_subs == null) { TryInit(); return; }
            CheckHurry();
        }

        void TryInit()
        {
            var s = GameContext.Services;   // StoryDirector đăng ký ở Start nên có thể tới muộn hơn
            if (s == null || !s.TryGet(out _story) || !s.TryGet(out EventBus bus) || !s.TryGet(out _areas)) return;
            s.TryGet(out _world); s.TryGet(out _watch); s.TryGet(out _time); s.TryGet(out _machine);
            _subs = new[]
            {
                bus.Subscribe<RepairTaskCompleted>(OnTask),
                bus.Subscribe<AreaChanged>(OnArea),
                bus.Subscribe<FlagChanged>(OnFlag),
            };
        }

        void OnDestroy() { if (_subs != null) foreach (var sub in _subs) sub.Dispose(); }

        void OnTask(RepairTaskCompleted e)
        {
            if (_world.IsSet(StoryFlags.Practice)) return;   // đang thử sửa chữa: không xen thoại cốt truyện
            if (System.Array.IndexOf(ActOne, e.TaskId) >= 0)
            {
                var lines = _story.Line(StoryIds.ActOneCheer).Split('|');
                Show(lines[_cheers++ % lines.Length], 5f);
            }
            else if (e.TaskId == "R04") Show(_story.Line(StoryIds.M01On) + "\n" + _story.Line(StoryIds.AfterR04), 14f);
            else if (e.TaskId == "R07" && _watch.Location == WatchLocation.NolanHas) _story.Say(StoryIds.AfterR07, 12f);
            else if (e.TaskId == "R20") StartCoroutine(FlashPassengers());
        }

        // Màn hình M05 chớp 2 giây rồi Nolan vội tắt (GDD v3.4 §4.2, §8.3). Đọc lại được ở màn đồng hồ.
        IEnumerator FlashPassengers()
        {
            _story.Say(StoryIds.MachineLog, 2f);
            yield return new WaitForSecondsRealtime(2f);
            _story.Say(StoryIds.M05Flash, 6f);
        }

        void OnArea(AreaChanged e)
        {
            var area = _areas.CurrentDefinition;
            if (area == null) return;
            if (area.IsHub)
            {
                if (_world.IsSet(VillageFlags.ShedOpened) && _world.Set(ShedSaid)) _story.Say(StoryIds.ShedVisited);
                return;
            }
            if (_watch.Location != WatchLocation.NolanHas || _world.IsSet(StoryFlags.WatchNoticed)) return;
            if (_world.Set(BareWristSaid)) _story.Say(StoryIds.BareWrist);
        }

        void OnFlag(FlagChanged e)
        {
            if (e.Value && e.Flag == StoryFlags.TruthKnown && !_watch.TrapDone) _story.Say(StoryIds.TruthWait);
        }

        // Chiều "ngày 3", máy chưa tới 90 %, người chơi chưa biết sự thật: Nolan lỡ lời (GDD v3.4 §8.3).
        void CheckHurry()
        {
            if (_time == null || _machine == null || _time.Day != TimeManager.TotalDays || _time.Phase != DayPhase.Day) return;
            if (_time.PhaseRemaining > _time.Pace.DaySeconds * 0.5f || _machine.ProgressUnits() >= HurryBelowUnits) return;
            var area = _areas.CurrentDefinition;
            if (area == null || !area.IsHub || _world.IsSet(StoryFlags.TruthKnown) || !_world.Set(HurrySaid)) return;
            _story.Say(StoryIds.Day3Hurry, 10f);
        }

        void Show(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text) || !GameContext.Services.TryGet(out ToastState toast)) return;
            toast.Text = text; toast.Until = Time.unscaledTime + seconds;
        }
    }
}
