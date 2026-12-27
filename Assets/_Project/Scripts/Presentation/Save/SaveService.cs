using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Player;
using SevenDays.Presentation.World;
using SevenDays.Save;
using UnityEngine;

namespace SevenDays.Presentation.SaveSystem
{
    /// <summary>
    /// Lưu/nạp tối thiểu (S5.7). Tự lưu khi đổi pha (đầu sáng/đầu tối) và khi thoát; Load đưa ngày/pha/giây, cờ, seed, khu và vị trí về
    /// đúng lúc lưu. Giao dịch có hiệu ứng phụ (túi đồ, mẻ, sửa chữa) sẽ gắn vào đây ở GĐ6 theo GDD §11.1/§11.5.
    /// Không tự nạp khi khởi động trừ khi bật <c>continueOnStart</c> (mặc định tắt để test dễ).
    /// </summary>
    public sealed class SaveService : MonoBehaviour
    {
        [SerializeField] string fileName = "savegame.json";
        [SerializeField] bool continueOnStart = false;

        SaveFileStore _store;
        TimeManager _time;
        WorldState _world;
        PlacementSeed _seed;
        Inventory _inventory;
        MachineState _machine;
        IAreaService _areas;
        EventBus _bus;
        System.IDisposable _subPhase, _subArea, _subTask, _subClose, _subBook, _subState;
        RepairCatalog _repairCatalog;
        ToastState _toast;
        SaveData _pendingLoad;
        GameStateStack _state; MainMenuState _menu;
        bool _queued, _wasBusy;       // tự lưu tới lúc đang bận thì chờ; trạng thái bận ở lần đổi trước
        EndingId _resumeEnding;       // vừa nạp một lượt đã kết thúc: chờ khu nạp xong rồi phát lại đúng kết thúc đó
        SaveData _beforeBusy;         // bản chụp ngay trước khi vào khoang sửa/hội thoại, dùng nếu tắt game giữa chừng

        /// <summary>Có bản lưu đọc được và khu đã lưu còn tồn tại. Đọc file, nên chỉ gọi khi cần, không gọi mỗi khung hình.</summary>
        public bool HasSave => _store != null && IsLoadable(_store.Read());
        /// <summary>Có file lưu nhưng không dùng được (hỏng, rỗng, phiên bản lạ, khu không còn).</summary>
        public bool HasDamagedSave => _store != null && _store.Exists && !HasSave;
        /// <summary>Đủ dịch vụ và khu đã nạp xong: lúc này <see cref="Load"/> mới chạy được.</summary>
        public bool CanLoadNow => _ready && !_areas.IsTransitioning && !_areas.Current.IsEmpty;
        public bool IsReady => _ready;
        public string Path => _store?.Path;

        bool _ready;

        void Start() { TryInit(); }

        // AreaManager (và dịch vụ khác) có thể đăng ký muộn hơn Start của component này → thử lại tới khi đủ.
        void Update()
        {
            if (!_ready) { TryInit(); return; }
            if (_resumeEnding != EndingId.None)
            {
                if (_areas.IsTransitioning || (_state != null && _state.Contains(GameState.Loading))) return;
                var id = _resumeEnding;
                if (GameContext.Services.TryGet(out Story.StoryDirector story)) story.ResumeEnding(id);
                _resumeEnding = EndingId.None;
                return;
            }
            if (_queued && CanSave) Save();
        }

        void TryInit()
        {
            var s = GameContext.Services;
            if (s == null || !s.TryGet(out _time) || !s.TryGet(out _world) || !s.TryGet(out _seed) || !s.TryGet(out _inventory) || !s.TryGet(out _areas) || !s.TryGet(out _bus)) return;
            s.TryGet(out _machine); s.TryGet(out _toast); s.TryGet(out _state); s.TryGet(out _menu);
            var root = FindFirstObjectByType<GameRoot>();
            _repairCatalog = root != null ? root.RepairCatalog : null;
            _store = new SaveFileStore(System.IO.Path.Combine(Application.persistentDataPath, fileName));
            _subPhase = _bus.Subscribe<DayPhaseChanged>(OnPhase);
            _subArea = _bus.Subscribe<AreaChanged>(OnArea);
            // Lưu nguyên tử sau mỗi giao dịch có hiệu ứng phụ (GDD §11.1): xong một việc R, đọc sách, rời khoang.
            _subTask = _bus.Subscribe<RepairTaskCompleted>(_ => SaveAfterTask());
            _subClose = _bus.Subscribe<RepairWorkspaceClosed>(_ => AutoSave());
            _subBook = _bus.Subscribe<BookRead>(_ => AutoSave());
            _subState = _bus.Subscribe<GameStateChanged>(OnState);
            s.Register(this);
            _ready = true;
            if (continueOnStart && HasSave) Load();
        }

        void OnDestroy() { _subPhase?.Dispose(); _subArea?.Dispose(); _subTask?.Dispose(); _subClose?.Dispose(); _subBook?.Dispose(); _subState?.Dispose(); }

        /// <summary>Tóm tắt 3 dòng cho nút Continue (không chứa đáp án). Rỗng nếu chưa có save.</summary>
        public string[] ContinueSummary()
        {
            var d = _store != null ? _store.Read() : null;
            return d == null ? new string[0] : SevenDays.Core.ContinueSummary.Build(d, _repairCatalog != null ? _repairCatalog.Tasks : null);
        }
        void OnApplicationQuit()
        {
            if (CanSave) Save();
            else if (_beforeBusy != null && Storable) _store.Write(_beforeBusy);
        }

        // Có ván đang chơi, chưa kết thúc, không ở giữa chuyển khu hay đang nạp. Ở menu chính thì chưa có gì để lưu.
        bool Storable => _store != null && !_areas.IsTransitioning && _pendingLoad == null && _resumeEnding == EndingId.None && _time.Phase != DayPhase.Expired
            && (_state == null || !_state.IsEnded) && (_menu == null || !_menu.Visible)
            && !_world.IsSet(StoryFlags.Practice);   // chế độ thử sửa chữa không đụng tới bản lưu

        // Không lưu khi đang sửa, đang thoại hay đang có hoạt cảnh (đề cương 5.3.3), để không khôi phục vào giữa một thao tác.
        bool Busy => _state != null && (_state.IsEnded || _state.Contains(GameState.Repair) || _state.Contains(GameState.Activation) || _state.Contains(GameState.Dialogue)
            || _state.Contains(GameState.Cutscene) || _state.Contains(GameState.Loading) || _state.Contains(GameState.Resolving));

        bool CanSave => Storable && !Busy;

        /// <summary>Lưu ngay nếu được, đang bận thì lưu khi trở lại đi lại.</summary>
        void AutoSave() { if (CanSave) Save(); else if (Storable) _queued = true; }

        /// <summary>Vừa xong trọn một việc sửa: không còn thao tác dở nên lưu ngay dù khoang sửa còn mở.</summary>
        void SaveAfterTask() { if (Storable) Write(); }

        void OnState(GameStateChanged e)
        {
            bool busy = Busy;
            if (busy && !_wasBusy) _beforeBusy = Storable ? Capture() : null;
            else if (!busy) _beforeBusy = null;
            _wasBusy = busy;
        }

        void OnPhase(DayPhaseChanged e)
        {
            if (e.Current == DayPhase.Day || e.Current == DayPhase.Night) AutoSave();
        }

        public bool Save()
        {
            return CanSave && Write();
        }

        /// <summary>Ghi kết quả trước khi phát cảnh kết (đề cương 6.2.3): "Tiếp tục" đọc lại kết quả này, không quay về trước lúc chọn (BUG-12).</summary>
        public bool RecordEnding(EndingId id)
        {
            if (_store == null || id == EndingId.None || _world.IsSet(StoryFlags.Practice)) return false;
            var data = Capture();
            data.Ending = (int)id;
            return Write(data);
        }

        /// <summary>Bản lưu hiện có là một lượt đã kết thúc. Đọc file, không gọi mỗi khung hình.</summary>
        public bool HasEndedSave => _store != null && EndingOf(_store.Read()) != EndingId.None;

        static EndingId EndingOf(SaveData d) => d != null && System.Enum.IsDefined(typeof(EndingId), d.Ending) ? (EndingId)d.Ending : EndingId.None;

        SaveData Capture()
        {
            var player = FindFirstObjectByType<PlayerController>();
            Vector3 pos = player != null ? player.transform.position : Vector3.zero;
            float yaw = player != null ? player.transform.eulerAngles.y : 0f;
            return SaveMapper.Capture(_time, _world, _seed, _inventory, _areas.Current.Value, pos, yaw, _machine);
        }

        bool Write() => Write(Capture());

        bool Write(SaveData data)
        {
            _queued = false;
            bool ok = _store.Write(data);
            if (ok) _beforeBusy = null;   // bản vừa ghi mới hơn bản chụp
            else if (_toast != null) { _toast.Text = "Không lưu được tiến trình. Kiểm tra dung lượng trống và quyền ghi của ổ đĩa."; _toast.Until = Time.unscaledTime + 8f; }
            if (ok) Debug.Log($"[Save] Đã lưu ngày {data.Day} pha {(DayPhase)data.Phase} khu {data.AreaId} → {_store.Path}");
            return ok;
        }

        public bool Load()
        {
            if (_store == null || _areas.IsTransitioning) return false;
            var d = _store.Read();
            // Kiểm khu trước khi áp dữ liệu, để bản lưu hỏng không làm trạng thái dở dang.
            if (!IsLoadable(d)) { Debug.LogWarning("[Save] Không có save hợp lệ."); return false; }

            SaveMapper.Apply(d, _time, _world, _seed, _inventory, _machine);
            var target = new AreaId(string.IsNullOrEmpty(d.AreaId) ? _areas.Current.Value : d.AreaId);
            _pendingLoad = d;
            _queued = false; _beforeBusy = null;
            if (!_areas.GoTo(target, null, 0f)) { _pendingLoad = null; return false; }
            return true;
        }

        bool IsLoadable(SaveData d)
        {
            if (d == null) return false;
            if (string.IsNullOrEmpty(d.AreaId) || _areas == null || _areas.Areas == null) return true;
            foreach (var a in _areas.Areas) if (a != null && a.AreaId.Value == d.AreaId) return true;
            return false;
        }

        public void DeleteSave() => _store?.Delete();

        // Sau khi nạp khu xong → đặt Player về đúng chỗ đã lưu và làm mới vị trí vật phẩm theo seed đã khôi phục.
        void OnArea(AreaChanged e)
        {
            if (_pendingLoad == null) return;
            var d = _pendingLoad; _pendingLoad = null;
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) player.Teleport(d.AreaId == "BASE" ? Repair.MachineStages.OutOfMachine(new Vector3(d.PlayerX, d.PlayerY, d.PlayerZ)) : new Vector3(d.PlayerX, d.PlayerY, d.PlayerZ), Quaternion.Euler(0f, d.PlayerYaw, 0f));
            var resolver = FindFirstObjectByType<PlacementResolver>();
            if (resolver != null) resolver.Refresh();
            _resumeEnding = EndingOf(d);
            Debug.Log($"[Save] Đã nạp ngày {_time.Day} pha {(DayPhase)d.Phase}, còn {d.PhaseRemaining:0}s");
            if (_toast != null && _resumeEnding == EndingId.None) { _toast.Text = string.Join("\n", SevenDays.Core.ContinueSummary.Build(d, _repairCatalog != null ? _repairCatalog.Tasks : null)); _toast.Until = Time.unscaledTime + 6f; }
        }
    }
}
