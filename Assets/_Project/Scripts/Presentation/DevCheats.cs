#if UNITY_EDITOR || DEVELOPMENT_BUILD
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation
{
    /// <summary>
    /// Phím gian lận để người dùng tự test (chỉ Editor/Development build; KHÔNG vào bản phát hành).
    /// F1 cờ R05Completed (bật cổng căn cứ) · F2 A02DestinationUnlocked · F3 A03Unlocked · F4 bỏ qua pha (như nghỉ, không cần ghế) ·
    /// F5 tua nhanh 30 s đồng hồ · F6 lưu · F7 nạp · F8 xóa save · F9 hiện/ẩn trợ giúp.
    /// Tên cờ là tạm (DECISIONS D-016) cho tới khi RepairManager/Quest định nghĩa cờ thật.
    /// </summary>
    public sealed class DevCheats : MonoBehaviour
    {
        // ---- Luôn đủ vật liệu: mặc định TẮT, bật ở menu SevenDays/Thử nghiệm khi cần (chỉ trong Unity). Bản build không có. ----
        public const string FreeMaterialsKey = "SevenDays.FreeMaterials";
        /// <summary>Test tự động chơi theo luật thật nên tắt chế độ này.</summary>
        public static bool SuppressFreeMaterials;

        public static bool FreeMaterials
        {
#if UNITY_EDITOR
            get => !SuppressFreeMaterials && UnityEditor.EditorPrefs.GetBool(FreeMaterialsKey, false);
#else
            get => false;
#endif
        }

        float _nextTopUp;

        void TopUpMaterials()
        {
            if (_inv == null || _machine == null || Time.unscaledTime < _nextTopUp || !FreeMaterials) return;
            _nextTopUp = Time.unscaledTime + 0.5f;
            // Chỉ khi đang chơi: ở menu hay lúc nạp thì túi đồ sắp bị thay bằng dữ liệu lưu.
            if (GameContext.Services == null || !GameContext.Services.TryGet(out GameStateStack st) || (st.Current != GameState.Playing && st.Current != GameState.Repair)) return;
            RepairSupplies.TopUp(_machine, _inv);
        }

        WorldState _world;
        TimeManager _time;
        bool _help;   // F9 mới hiện dòng phím DEV, để màn chơi sạch

        MachineState _machine;
        Inventory _inv;

        void Start()
        {
            var s = GameContext.Services;
            if (s != null) { s.TryGet(out _world); s.TryGet(out _time); s.TryGet(out _machine); s.TryGet(out _inv); }
        }

        void Update()
        {
            TopUpMaterials();
            var kb = Keyboard.current;
            if (kb == null || _world == null) return;
            if (kb.f1Key.wasPressedThisFrame) { _machine?.ForceComplete("R05"); Debug.Log("[DevCheats] R05 hoàn tất (DEV)"); }
            if (kb.f10Key.wasPressedThisFrame && _inv != null) { foreach (var c in new[] { "CRA01", "CRA02", "CON01", "CON02", "MAT04" }) _inv.Add(new ItemId(c), 1); _inv.Add(new ItemId("CRA03"), 1, "H"); _inv.Add(new ItemId("CRA03"), 1, "N"); _inv.Add(new ItemId("CON01"), 1); _inv.Add(new ItemId("COM01"), 1); _inv.Add(new ItemId("CRA04"), 1); _inv.Add(new ItemId("COM02"), 1); _inv.Add(new ItemId("CON03"), 2); _inv.Add(new ItemId("COM03"), 2); _inv.Add(new ItemId("COM04"), 1); _inv.Add(new ItemId("COM05"), 1); _inv.Add(new ItemId("CRA06"), 1); Debug.Log("[DevCheats] +vật tư sửa M01–M06 (DEV, chưa có gia công/Q06/Q10)"); }
            if (kb.f11Key.wasPressedThisFrame && _inv != null) { _inv.Add(new ItemId("CRA01"), 1, CraftQuality.Fine); _inv.Add(new ItemId("CRA05"), 1, CraftQuality.Fine); _inv.Add(new ItemId("CRA03"), 1, "H" + CraftQuality.Fine); _inv.Add(new ItemId("CRA03"), 1, "N" + CraftQuality.Fine); _inv.Add(new ItemId("COM01"), 1, FuseRules.VariantB); _inv.Add(new ItemId("CRA04"), 1, CraftQuality.Fine); _inv.Add(new ItemId("COM02"), 1, CoolingRules.PumpVariantB); _inv.Add(new ItemId("COM04"), 1, ControlRules.ChipVariantB); _inv.Add(new ItemId("CRA06"), 1, CraftQuality.Fine); Debug.Log("[DevCheats] +thành phẩm kỹ CRA01/03/04/05/06 và COM01-B/COM02-B/COM04-B (DEV)"); }
            if (kb.f12Key.wasPressedThisFrame)
            {
                foreach (var b in new[] { "BOOK01", "BOOK02", "BOOK03" }) Flag("Book_" + b);
                if (kb.shiftKey.isPressed) for (int i = 9; i <= 16; i++) _machine?.ForceComplete("R" + i.ToString("00"));
                Debug.Log("[DevCheats] Đã đọc 3 sách (Shift: hoàn tất luôn R09–R16) (DEV)");
            }
            if (kb.f2Key.wasPressedThisFrame) Flag("A02DestinationUnlocked");
            if (kb.f3Key.wasPressedThisFrame) Flag("A03Unlocked");
            if (kb.f4Key.wasPressedThisFrame)
            {
                // Đang ở đoạn mở đầu thì F4 bỏ qua nó (chưa có pha để nghỉ).
                if (_time.Phase == DayPhase.DayOpening && GameContext.Services.TryGet(out Story.StoryDirector story)) { story.SkipPrologue(); Debug.Log("[DevCheats] Bỏ qua mở đầu"); }
                else Debug.Log("[DevCheats] Rest → " + _time.Rest());
            }
            if (kb.f5Key.wasPressedThisFrame) _time.Tick(30f, true);
            if (kb.f6Key.wasPressedThisFrame && GameContext.Services.TryGet<SaveSystem.SaveService>(out var sv)) Debug.Log("[DevCheats] Save → " + sv.Save());
            if (kb.f7Key.wasPressedThisFrame && GameContext.Services.TryGet<SaveSystem.SaveService>(out var ld)) Debug.Log("[DevCheats] Load → " + ld.Load());
            if (kb.f8Key.wasPressedThisFrame && GameContext.Services.TryGet<SaveSystem.SaveService>(out var dl)) { dl.DeleteSave(); Debug.Log("[DevCheats] Đã xóa save"); }
            if (kb.f9Key.wasPressedThisFrame) _help = !_help;
            if (kb.ctrlKey.isPressed) StoryCheats(kb);
            if (kb.shiftKey.isPressed) BayCheats(kb);
        }

        // Ctrl+1…4: xem thẳng kết thúc SE/BE/NE/GE. Ctrl+5: xong mọi việc trừ R04, R07, R08 để thử hai lần mất đồng hồ. Ctrl+6: biết sự thật.
        void StoryCheats(Keyboard kb)
        {
            if (GameContext.Services.TryGet<Story.StoryDirector>(out var story))
            {
                if (kb.digit1Key.wasPressedThisFrame) story.BeginEnding(EndingId.LeftBehind);
                else if (kb.digit2Key.wasPressedThisFrame) story.BeginEnding(EndingId.Stranded);
                else if (kb.digit3Key.wasPressedThisFrame) story.BeginEnding(EndingId.AloneHome);
                else if (kb.digit4Key.wasPressedThisFrame) story.BeginEnding(EndingId.TogetherHome);
            }
            if (kb.digit5Key.wasPressedThisFrame && _machine != null)
            {
                foreach (var t in _machine.Tasks) if (!t.preInstalled && t.id != "R04" && t.id != "R07" && t.id != "R08") _machine.ForceComplete(t.id);
                if (_inv != null) { _inv.Add(new ItemId("CON02"), 1); _inv.Add(new ItemId("CRA05"), 1); }
                foreach (var b in new[] { "BOOK01", "BOOK02", "BOOK03" }) Flag("Book_" + b);
            }
            if (kb.digit6Key.wasPressedThisFrame) { Flag(StoryFlags.Page2.Value); Flag(StoryFlags.TruthKnown.Value); }
        }

        // Shift+7/8/9: mở thẳng khoang M01/M02/M05 (xem bảng sửa mà không cần đi tới cỗ máy). Ctrl+số bị Editor chiếm.
        void BayCheats(Keyboard kb)
        {
            string bay = kb.digit7Key.wasPressedThisFrame ? "M01" : kb.digit8Key.wasPressedThisFrame ? "M02" : kb.digit9Key.wasPressedThisFrame ? "M05" : null;
            if (bay == null) return;
            foreach (var b in FindObjectsByType<Repair.RepairBay>(FindObjectsSortMode.None))
                if (b.ModuleId == bay) { b.Interact(); Debug.Log("[DevCheats] Mở khoang " + bay); break; }
        }

        void Flag(string name)
        {
            _world.Set(new FlagId(name));
            Debug.Log("[DevCheats] Đặt cờ " + name);
        }

        void OnGUI()
        {
            if (!_help) return;
            GUI.Label(new Rect(12f, Screen.height - 28f, Screen.width - 24f, 24f), "DEV [" + (GameContext.Services != null && GameContext.Services.TryGet(out GameStateStack st) ? st.Current.ToString() : "") + "]: F1 R05 · F10 +vật tư · F11 +CRA kỹ · F12 sách (Shift: +R09–R16) · F2 A02 · F3 A03 · F4 nghỉ/bỏ qua pha (mở đầu: bỏ qua) · F5 +30s · F6 lưu · F7 nạp · F8 xóa save · F9 ẩn · Ctrl+1–4 kết thúc · Ctrl+5 còn R04/R07/R08 · Ctrl+6 sự thật · Shift+7/8/9 khoang M01/M02/M05");
        }
    }
}
#endif
