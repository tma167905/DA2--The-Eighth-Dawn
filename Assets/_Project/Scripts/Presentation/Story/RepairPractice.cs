using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Repair;
using SevenDays.Save;
using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Chế độ "Thử sửa chữa" ở menu chính: chọn một việc là vào thẳng khoang sửa, đủ sách và vật liệu, việc phải làm trước coi như đã xong.
    /// Dùng để trình bày nên có trong cả bản build. Cờ <see cref="StoryFlags.Practice"/> chặn mọi lần ghi bản lưu và các đoạn truyện xen ngang;
    /// rời chế độ này thì nạp lại cảnh để ván thật không lẫn dữ liệu thử.
    /// </summary>
    public sealed class RepairPractice
    {
        static readonly string[] Books = { "BOOK01", "BOOK02", "BOOK03" };

        readonly ServiceRegistry _services;
        readonly HashSet<string> _done = new HashSet<string>();
        MachineState _machine; Inventory _inv; WorldState _world; TimeManager _time;
        string _current;

        /// <summary>Đã vào ít nhất một việc: dữ liệu ván trong bộ nhớ không còn sạch.</summary>
        public bool Used { get; private set; }

        public RepairPractice(ServiceRegistry services)
        {
            _services = services;
            services.TryGet(out _machine); services.TryGet(out _inv); services.TryGet(out _world); services.TryGet(out _time);
        }

        /// <summary>Danh sách việc người chơi tự sửa (bỏ việc đã sửa sẵn), kèm dấu đã làm xong trong lần thử này.</summary>
        public void Fill(List<MainMenuState.PracticeRow> rows)
        {
            rows.Clear();
            if (_machine == null) return;
            foreach (var t in _machine.Tasks)
                if (!t.preInstalled) rows.Add(new MainMenuState.PracticeRow { Id = t.id, Title = t.title, Module = t.module, Done = _done.Contains(t.id) });
        }

        static RepairBay Bay(string module)
        {
            foreach (var b in Object.FindObjectsByType<RepairBay>(FindObjectsSortMode.None)) if (b.ModuleId == module) return b;
            return null;
        }

        /// <summary>Căn cứ đã nạp xong và khoang của việc này dùng được chưa.</summary>
        public bool Ready(string id) => _machine != null && _inv != null && _world != null && _time != null
            && _services.TryGet(out IAreaService areas) && !areas.IsTransitioning && _services.TryGet(out StoryDirector _)
            && _machine.TryGetTask(id, out var t) && Bay(t.module) is RepairBay bay && bay.CanInteract(out _);

        /// <summary>Đưa máy về trạng thái "tới lượt việc này". Gọi khi menu còn mở; sau đó đóng menu rồi <see cref="Open"/>.</summary>
        public void Prepare(string id)
        {
            Used = true;
            _current = id;
            Setup();
            _machine.Restore(RepairSupplies.ReadyFor(_machine, id, _done));
            RepairSupplies.TopUp(_machine, _inv, true);
            // Mài lõi là việc chọn đá theo máy đo, nên đưa đủ bốn mẫu.
            foreach (var sample in new[] { "A", "D", "E" })
                if (_inv.Available(new ItemId("MAT04"), sample) == 0) _inv.Add(new ItemId("MAT04"), 1, sample);
        }

        /// <summary>Đưa ván trong bộ nhớ về trạng thái thử: không ghi bản lưu, đủ sách, không có hai lần mất đồng hồ, luôn là ban ngày.</summary>
        void Setup()
        {
            _world.Set(StoryFlags.Practice);   // trước mọi thay đổi khác để không có gì được tự lưu
            _world.Set(StoryFlags.TrapDone);   // không có hai lần mất đồng hồ
            foreach (var b in Books) _world.Set(new FlagId("Book_" + b));
            if (_services.TryGet(out StoryDirector story)) story.SkipPrologue();
            _time.ConfirmDayOpening();
            KeepDaylight(float.MaxValue);
        }

        /// <summary>Mọi việc đã xong: máy đầy đủ, chọn được cả hai cách trở về. Gọi khi menu còn mở, sau đó đóng menu rồi mở bảng khởi động.</summary>
        public void PrepareLaunch()
        {
            Setup();
            _machine.Restore(RepairSupplies.ReadyFor(_machine, "", _done));   // "" = không chừa lại việc nào
            _world.Set(StoryFlags.TruthKnown);
        }

        public bool Open()
        {
            if (!_machine.TryGetTask(_current, out var t) || !(Bay(t.module) is RepairBay bay)) return false;
            bay.Interact();
            return bay.SelectTaskById(_current);
        }

        /// <summary>Trong khoang có thể làm tiếp việc khác nên bù vật liệu ngay khi xong một việc.</summary>
        public void OnTaskDone(string id)
        {
            if (!Used) return;
            _done.Add(id);
            RepairSupplies.TopUp(_machine, _inv, true);
        }

        /// <summary>Đồng hồ vẫn chạy (máy nguội dần cần nó) nhưng không bao giờ hết ngày.</summary>
        public void Tick() { if (Used) KeepDaylight(90f); }

        void KeepDaylight(float below)
        {
            if (_time.Phase == DayPhase.Day && _time.PhaseRemaining >= below) return;
            var s = _time.Snapshot();
            s.Day = 1; s.Phase = DayPhase.Day; s.PhaseRemaining = _time.Pace.DaySeconds;
            _time.Restore(s);
        }
    }
}
