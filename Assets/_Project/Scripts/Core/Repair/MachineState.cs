using System;
using System.Collections.Generic;
using SevenDays.Data;
using SevenDays.Save;

namespace SevenDays.Core
{
    /// <summary>Trạng thái một việc sửa (GDD §11.5.A). Locked là kết quả kiểm tra động, KHÔNG lưu.</summary>
    public enum RepairStatus { NotStarted = 0, InProgress = 1, Completed = 2, Damaged = 3, ReRepairing = 4 }

    /// <summary>Sự kiện: người chơi rời khoang sửa chữa (lưu ngay khi thoát, GDD §11.1).</summary>
    public readonly struct RepairWorkspaceClosed { }

    /// <summary>Sự kiện: một việc sửa hoàn tất (xác nhận đạt + giao dịch vật tư thành công).</summary>
    public readonly struct RepairTaskCompleted
    {
        public readonly string TaskId;
        public RepairTaskCompleted(string id) { TaskId = id; }
    }

    /// <summary>
    /// MachineState (S6.6): trạng thái GỐC của 24 việc (Status, EverCompleted, MaterialConsumed). T, cờ chức năng, Locked đều
    /// DẪN XUẤT/tính lại (GDD §7, §11.5). Hoàn tất là giao dịch nguyên tử: kiểm tra phụ thuộc + sách + vật tư, trừ vật tư (chỉ lần đầu),
    /// đổi trạng thái; thất bại thì không đổi gì. Cờ "&lt;Rxx&gt;Completed" trong WorldState chỉ là bản phản chiếu để hệ khác đọc.
    /// </summary>
    public sealed class MachineState
    {
        sealed class Rec { public RepairStatus Status; public bool Ever; public bool Consumed; public int Step; public string Puzzle = ""; }

        readonly RepairTaskEntry[] _tasks;
        readonly Dictionary<string, Rec> _rec = new Dictionary<string, Rec>(StringComparer.Ordinal);
        readonly WorldState _world;

        public event Action<string> TaskCompleted;

        public MachineState(WorldState world, IEnumerable<RepairTaskEntry> tasks)
        {
            _world = world;
            _tasks = new List<RepairTaskEntry>(tasks ?? Array.Empty<RepairTaskEntry>()).ToArray();
            foreach (var t in _tasks) _rec[t.id] = new Rec();
            ApplyPreInstalled();
        }

        /// <summary>Việc đã sửa sẵn luôn ở trạng thái hoàn tất, cả với save cũ chưa ghi chúng. Không phát TaskCompleted.</summary>
        void ApplyPreInstalled()
        {
            foreach (var t in _tasks)
            {
                if (!t.preInstalled) continue;
                var r = _rec[t.id];
                r.Status = RepairStatus.Completed; r.Ever = true; r.Consumed = true; r.Step = 0; r.Puzzle = "";
                MirrorFlag(t.id);
            }
        }

        public IReadOnlyList<RepairTaskEntry> Tasks => _tasks;

        public bool TryGetTask(string id, out RepairTaskEntry e)
        {
            foreach (var t in _tasks) if (t.id == id) { e = t; return true; }
            e = default; return false;
        }

        /// <summary>Tên việc cho người chơi; chưa đặt tên thì trả mã.</summary>
        public string TaskName(string id) => TryGetTask(id, out var t) && !string.IsNullOrEmpty(t.title) ? t.title : id;

        public RepairStatus Status(string id) => _rec.TryGetValue(id, out var r) ? r.Status : RepairStatus.NotStarted;
        public bool EverCompleted(string id) => _rec.TryGetValue(id, out var r) && r.Ever;
        public bool MaterialConsumed(string id) => _rec.TryGetValue(id, out var r) && r.Consumed;
        public bool IsCompleted(string id) => Status(id) == RepairStatus.Completed;

        /// <summary>Phụ thuộc chưa đạt (Locked động). Rỗng = đủ điều kiện vào việc.</summary>
        public List<string> MissingPrerequisites(string id)
        {
            var miss = new List<string>();
            if (!TryGetTask(id, out var t)) { miss.Add("Không có việc " + id); return miss; }
            if (t.prerequisites != null)
                foreach (var p in t.prerequisites) if (!IsCompleted(p)) miss.Add($"Cần xong việc “{TaskName(p)}” trước");
            return miss;
        }

        /// <summary>Mọi thứ còn thiếu để XÁC NHẬN hoàn tất (phụ thuộc + sách + vật tư). Liệt kê hết, không dừng ở cái đầu tiên.</summary>
        public List<string> MissingToConfirm(string id, Inventory inv, KnowledgeState know, string partVariant = null)
        {
            var miss = MissingPrerequisites(id);
            if (!TryGetTask(id, out var t)) return miss;
            if (t.books != null)
                foreach (var b in t.books) if (!know.HasBook(new BookId(b))) miss.Add($"Cần đọc {b}");
            if (t.items != null)
                foreach (var r in t.items)
                {
                    if (!r.consumed && r.item.StartsWith("TOOL", StringComparison.Ordinal)) continue;   // TOOL01–06 cấp 1 có từ đầu, không độ bền (GDD §4.4)
                    int need = Math.Max(1, r.amount);
                    if (inv.Available(new ItemId(r.item), VariantToUse(inv, r, partVariant)) < need) miss.Add($"Thiếu {r.item}{(string.IsNullOrEmpty(r.variant) ? "" : "-" + r.variant)} ×{need}");
                }
            return miss;
        }

        /// <summary>Một thứ còn thiếu để bắt đầu việc sửa.</summary>
        public readonly struct Shortage
        {
            public readonly string Id; public readonly int Have, Need; public readonly bool IsBook;
            public Shortage(string id, int have, int need, bool isBook) { Id = id; Have = have; Need = need; IsBook = isBook; }
        }

        /// <summary>
        /// Sách và vật liệu còn thiếu ngay từ lúc mở việc. Vật phẩm tính gộp mọi biến thể (bản kỹ, mẫu đá, chip loại B),
        /// vì người chơi chọn biến thể trong lúc làm. Việc đã xong hoặc đang sửa lại (miễn phí) thì không thiếu gì.
        /// </summary>
        public List<Shortage> MissingToStart(string id, Inventory inv, KnowledgeState know)
        {
            var miss = new List<Shortage>();
            if (!TryGetTask(id, out var t) || IsCompleted(id) || IsFreeRepair(_rec[id])) return miss;
            if (t.books != null)
                foreach (var b in t.books) if (!know.HasBook(new BookId(b))) miss.Add(new Shortage(b, 0, 1, true));
            if (t.items == null) return miss;
            foreach (var r in t.items)
            {
                if (!r.consumed && r.item.StartsWith("TOOL", StringComparison.Ordinal)) continue;
                int need = Math.Max(1, r.amount), have = 0;
                foreach (var st in inv.Stacks()) if (st.Item == new ItemId(r.item)) have += inv.Available(st.Item, st.Variant);
                if (have < need) miss.Add(new Shortage(r.item, have, need, false));
            }
            return miss;
        }

        /// <summary>Sửa lại việc từng xong: không đòi vật tư đã trừ lần đầu.</summary>
        static bool IsFreeRepair(Rec r) => r.Consumed && (r.Status == RepairStatus.Damaged || r.Status == RepairStatus.ReRepairing);

        /// <summary>Thành phẩm CRA không chỉ định biến thể: ưu tiên bản gia công kỹ nếu đủ số lượng.</summary>
        static string VariantToUse(Inventory inv, RepairRequirement r, string prefer = null)
        {
            string v = r.variant ?? "";
            if (!string.IsNullOrEmpty(prefer) && (r.item.StartsWith("COM", StringComparison.Ordinal) || r.item.StartsWith("MAT", StringComparison.Ordinal))) return prefer;   // linh kiện hoặc mẫu đá do người chơi chọn
            if (r.item.StartsWith("CRA", StringComparison.Ordinal) && inv.Available(new ItemId(r.item), v + CraftQuality.Fine) >= Math.Max(1, r.amount))
                return v + CraftQuality.Fine;   // "" → "K"; dây "H"/"N" → "HK"/"NK"
            return v;
        }

        /// <summary>Bắt đầu làm một việc (mở workspace): NotStarted → InProgress; Damaged → ReRepairing, khi đủ phụ thuộc.</summary>
        public bool Begin(string id)
        {
            if (!_rec.TryGetValue(id, out var r) || MissingPrerequisites(id).Count > 0) return false;
            if (r.Status == RepairStatus.NotStarted) r.Status = RepairStatus.InProgress;
            else if (r.Status == RepairStatus.Damaged) r.Status = RepairStatus.ReRepairing;
            return true;
        }

        /// <summary>
        /// Xác nhận đạt → hoàn tất (nguyên tử). Chỉ trừ vật tư tiêu hao ở LẦN ĐẦU (sửa lại miễn phí, GDD §11.5.D).
        /// Thiếu gì thì trả danh sách và KHÔNG đổi gì.
        /// </summary>
        public bool TryComplete(string id, Inventory inv, KnowledgeState know, out List<string> missing, string partVariant = null, string outputVariant = "")
        {
            missing = MissingToConfirm(id, inv, know, partVariant);
            if (!_rec.TryGetValue(id, out var r) || r.Status == RepairStatus.Completed) { if (missing.Count == 0) missing.Add("Việc này đã hoàn tất"); return false; }
            // Sửa lại miễn phí: không đòi vật tư đã trừ lần đầu.
            if (IsFreeRepair(r)) { missing = MissingPrerequisites(id); }
            if (missing.Count > 0) return false;

            if (!r.Consumed)
            {
                TryGetTask(id, out var t);
                var needs = new List<ItemStack>();
                if (t.items != null) foreach (var q in t.items) if (q.consumed) needs.Add(new ItemStack(new ItemId(q.item), Math.Max(1, q.amount), VariantToUse(inv, q, partVariant)));
                if (needs.Count > 0 && !inv.TryConsume(needs)) { missing = new List<string> { "Không trừ được vật tư" }; return false; }
                if (!string.IsNullOrEmpty(t.output)) inv.Add(new ItemId(t.output), 1, outputVariant ?? "");   // R06 mài kỹ → CRA05 bản "K"   // cùng giao dịch với việc trừ vật tư, trước khi phát TaskCompleted
                r.Consumed = true;
            }
            r.Status = RepairStatus.Completed;
            r.Ever = true;
            r.Step = 0; r.Puzzle = "";   // xong thì không còn bước dở
            MirrorFlag(id);
            TaskCompleted?.Invoke(id);
            return true;
        }

        /// <summary>Chỉ cho DEV/test: hoàn tất không kiểm gì.</summary>
        public void ForceComplete(string id)
        {
            if (!_rec.TryGetValue(id, out var r) || r.Status == RepairStatus.Completed) return;
            r.Status = RepairStatus.Completed; r.Ever = true; r.Consumed = true; r.Step = 0; r.Puzzle = "";
            MirrorFlag(id);
            TaskCompleted?.Invoke(id);
        }

        void MirrorFlag(string id)
        {
            var f = new FlagId(id + "Completed");
            if (_rec[id].Status == RepairStatus.Completed) _world.Set(f); else _world.Clear(f);
        }

        // ---------- tiến độ thao tác dở (CurrentStep / PuzzleState, GDD §11.5.D) ----------

        public int CurrentStep(string id) => _rec.TryGetValue(id, out var r) ? r.Step : 0;
        public string PuzzleState(string id) => _rec.TryGetValue(id, out var r) ? r.Puzzle : "";

        /// <summary>Ghi bước dở để Continue trả về đúng chỗ. Bỏ qua khi việc đã Completed (không còn gì dở).</summary>
        public void SetProgress(string id, int step, string puzzle = "")
        {
            if (!_rec.TryGetValue(id, out var r) || r.Status == RepairStatus.Completed) return;
            r.Step = step; r.Puzzle = puzzle ?? "";
        }

        // ---------- dẫn xuất ----------

        /// <summary>T tính lại từ trạng thái, đơn vị 0,01 điểm % (tổng 10000, ngưỡng 8000; GDD §11.5.B). Chỉ việc Completed được tính.</summary>
        public int ProgressUnits()
        {
            int sum = 0;
            foreach (var t in _tasks) if (Status(t.id) == RepairStatus.Completed) sum += t.weightUnits;
            return sum;
        }

        public float ProgressPercent() => ProgressUnits() / 100f;

        // ---------- lưu/nạp ----------

        public List<RepairTaskDto> Snapshot()
        {
            var list = new List<RepairTaskDto>();
            foreach (var t in _tasks)
            {
                var r = _rec[t.id];
                if (r.Status == RepairStatus.NotStarted && !r.Ever && !r.Consumed && r.Step == 0 && string.IsNullOrEmpty(r.Puzzle)) continue;
                list.Add(new RepairTaskDto { Id = t.id, Status = (int)r.Status, EverCompleted = r.Ever, MaterialConsumed = r.Consumed, CurrentStep = r.Step, PuzzleState = r.Puzzle ?? "" });
            }
            return list;
        }

        public void Restore(IEnumerable<RepairTaskDto> dtos)
        {
            foreach (var r in _rec.Values) { r.Status = RepairStatus.NotStarted; r.Ever = false; r.Consumed = false; r.Step = 0; r.Puzzle = ""; }
            if (dtos != null)
                foreach (var d in dtos)
                    if (d != null && _rec.TryGetValue(d.Id, out var r)) { r.Status = (RepairStatus)d.Status; r.Ever = d.EverCompleted; r.Consumed = d.MaterialConsumed; r.Step = d.CurrentStep; r.Puzzle = d.PuzzleState ?? ""; }
            ApplyPreInstalled();
            foreach (var t in _tasks) MirrorFlag(t.id);   // cờ dẫn xuất tính lại từ trạng thái gốc
        }
    }
}
