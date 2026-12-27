using System;

namespace SevenDays.Core
{
    /// <summary>R05 (ME11 Sequence): mở các chốt đúng thứ tự 0,1,2…; sai thì đóng lại, thử lại miễn phí.</summary>
    public sealed class LatchSequence
    {
        public enum Result { Opened, Wrong, AllOpen }

        readonly int _count;
        public int Next { get; private set; }
        public int Count => _count;
        public bool AllOpen => Next >= _count;

        public LatchSequence(int count) { _count = Math.Max(1, count); }
        public bool IsOpen(int i) => i < Next;

        public Result Press(int index)
        {
            if (AllOpen) return Result.AllOpen;
            if (index == Next) { Next++; return AllOpen ? Result.AllOpen : Result.Opened; }
            Next = 0;                       // sai → đóng lại hết
            return Result.Wrong;
        }

        public void Restore(int next) { Next = Math.Max(0, Math.Min(next, _count)); }
    }

    /// <summary>R03 (ME03 Assembly): xoay bánh răng, sai góc ≤ dung sai (≤5° chuẩn). Góc đơn vị độ, ngược chiều kim đồng hồ.</summary>
    public static class GearRules
    {
        public const float StandardTolerance = 5f, FineTolerance = 10f;   // bản gia công kỹ được lệch gấp đôi

        /// <summary>Chênh lệch góc nhỏ nhất, trong [0,180].</summary>
        public static float Error(float angle, float target)
        {
            float d = Math.Abs((angle - target) % 360f);
            return d > 180f ? 360f - d : d;
        }

        public static bool Within(float angle, float target, float tolerance = StandardTolerance) => Error(angle, target) <= tolerance;

        /// <summary>Góc đích suy từ seed (30°…330°, bước 30°): cùng seed → cùng góc, không cần lưu thêm.</summary>
        public static float TargetFromSeed(int seed) => (SeededPlacement.Choose(seed, "R03_target", 11) + 1) * 30f;
    }

    /// <summary>Trạng thái màn sửa chữa cho UI (chỉ đọc).</summary>
    public sealed class RepairUiState
    {
        public bool Visible;
        public string Title = string.Empty;
        public string ProgressLine = string.Empty;
        public readonly System.Collections.Generic.List<string> Rows = new System.Collections.Generic.List<string>();
        public int Selected;
        public string Detail = string.Empty;       // việc đang chọn: trạng thái và lý do khóa
        public string Feedback = string.Empty;
        public float FeedbackUntil;
        public bool FeedbackBad;                   // phản hồi báo sai (tô đỏ), không phải lời hướng dẫn
        /// <summary>Bước cần làm ngay lúc này. Luôn hiện dưới bảng khi không có phản hồi nào đang hiện.</summary>
        public string Guide = string.Empty;
        /// <summary>Vật liệu, sách còn thiếu của việc đang chọn và chỗ kiếm; rỗng nếu đủ.</summary>
        public string Need = string.Empty;
        /// <summary>Ghi chú thêm ở cột trái (các lần thử trước khi hiệu chỉnh lõi).</summary>
        public string SideNote = string.Empty;
        /// <summary>Vừa làm xong việc nào, lúc nào (giờ thực) và tiến độ tăng bao nhiêu: để vẽ màn báo hoàn tất.</summary>
        public string DoneTitle = string.Empty;
        public float DoneAt = -100f, DoneGain;
        public const float DoneSeconds = 2.4f;
        public float Progress;                     // T theo phần trăm
        public readonly System.Collections.Generic.List<string> Names = new System.Collections.Generic.List<string>();   // tên việc, cùng thứ tự Rows
        public readonly System.Collections.Generic.List<RowMark> Marks = new System.Collections.Generic.List<RowMark>();
        public enum RowMark { Open, Done, Locked }

        /// <summary>Vùng màn hình dành cho bảng sửa (màn ảo cao 720): trái là cột việc, trên là lời thoại, dưới là phản hồi và dòng phím.</summary>
        public const float RefHeight = 720f, BoardLeft = 312f, BoardRightMargin = 16f, BoardTop = 122f, BoardBottom = 628f;
        public string HintLadder = string.Empty;   // gợi ý ba bậc (GDD v3.4 §5.3)
        public bool ManualVisible;
        public string ManualTitle = string.Empty, ManualText = string.Empty;   // trang phải: cách làm việc đang chọn
        public string ManualSymptoms = string.Empty;                            // trang trái: bảng tra triệu chứng của mô-đun
    }

    /// <summary>Bảng tra "nhìn thấy gì → hỏng ở đâu" của từng mô-đun (GDD v3.4 §5.3). Triệu chứng tả đúng hình trên bảng sửa trong game.</summary>
    public static class RepairSymptoms
    {
        public const string Heading = "Nhìn máy đoán bệnh";

        public static readonly (string module, string task, string see, string cause)[] All =
        {
            ("M01", "R03", "Trục trống cạnh bánh răng lớn", "Thiếu bánh răng nhỏ, làm một cái rồi lắp vào."),
            ("M01", "R02", "Tấm kết cấu vỡ làm hai nửa", "Ghép lại rồi hàn kín đường nứt."),
            ("M01", "R01", "Đường nứt đã hàn nhưng còn để trần", "Đậy tấm kết cấu mới lên và siết ốc."),
            ("M01", "R04", "Đủ chi tiết mà vòng quay vẫn đứng im", "Khô dầu, bôi trơn rồi chạy thử."),
            ("M05", "R17", "Hai công tắc cháy sém", "Tháo ra, thay hai công tắc mới."),
            ("M05", "R18", "Con chip dưới nắp khe bị cháy", "Thay chip đúng giao thức."),
            ("M05", "R19", "Màn hình báo CONFIG LOST", "Mất cấu hình, gạt lại sáu công tắc."),
            ("M05", "R20", "Màn hình báo CONFIG OK mà máy chưa chạy", "Chỉnh núm, bấm ký hiệu rồi chạy thử."),
            ("M02", "R05", "Lõi xám đục, nứt dọc thân", "Lõi hỏng, mở chốt và tháo ra."),
            ("M02", "R06", "Vỏ lõi trống", "Mài một lõi mới từ đá năng lượng."),
            ("M02", "R07", "Đã có lõi mới mà chốt còn mở", "Đặt lõi vào vỏ rồi khóa ba chốt."),
            ("M02", "R08", "Kim nhiệt, kim ổn định nằm ngoài vùng xanh", "Lõi chưa cân bằng, chỉnh núm P và K."),
        };

        /// <summary>Chữ của cả bảng cho một mô-đun; mô-đun không có việc nào phải sửa thì nói là đang chạy tốt.</summary>
        public static string For(string module)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var s in All)
                if (s.module == module) sb.Append(sb.Length > 0 ? "\n\n" : "").Append("• ").Append(s.see).Append("\n→ ").Append(s.cause);
            return sb.Length > 0 ? sb.ToString() : "Phần này đang chạy tốt, không có gì phải sửa.";
        }
    }

    /// <summary>Chỗ kiếm vật liệu và sách cho các việc sửa, để báo ngay khi mở việc chứ không đợi làm xong.</summary>
    public static class RepairSupplies
    {
        public static string Where(string id)
        {
            switch (id)
            {
                case "CRA02": return "làm ở bàn gia công trong căn cứ, tốn 1 hợp kim thô";
                case "CRA01": return "làm ở bàn gia công trong căn cứ, tốn 2 hợp kim thô";
                case "CRA05": return "mài từ đá năng lượng ở việc phía trên";
                case "CON01": case "COM03": return "Felix đưa sau khi giúp chỉnh hộp điều khiển";
                case "CON02": return "đổi với Felix bằng 2 quả phát sáng";
                case "COM04": case "BOOK02": return "tìm trong kho sau xưởng ở khu định cư";
                case "MAT04": return "nhặt ở bãi đá phía bắc khu định cư";
                case "BOOK01": case "BOOK03": return "hỏi Rowan ở khu định cư";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Bù vật liệu cho mọi việc chưa xong (chế độ thử). Thứ do việc khác làm ra (lõi mài từ đá) chỉ bù khi <paramref name="includeMade"/>.
        /// </summary>
        public static void TopUp(MachineState machine, Inventory inv, bool includeMade = false)
        {
            Ensure(inv, "MAT01", 2, "");   // đủ cho một mẻ gia công bất kỳ
            foreach (var t in machine.Tasks)
            {
                if (t.items == null || machine.IsCompleted(t.id)) continue;
                foreach (var need in t.items)
                    if (need.consumed && (includeMade || !MadeByTask(machine, need.item)))
                        Ensure(inv, need.item, System.Math.Max(1, need.amount), need.item == "MAT04" ? "B" : need.variant);   // mẫu đá B đạt máy đo
            }
        }

        static bool MadeByTask(MachineState machine, string item)
        {
            foreach (var t in machine.Tasks) if (t.output == item) return true;
            return false;
        }

        static void Ensure(Inventory inv, string item, int amount, string variant)
        {
            var id = new SevenDays.Data.ItemId(item);
            int have = inv.Available(id, variant);
            if (have < amount) inv.Add(id, amount - have, variant);
        }

        /// <summary>Trạng thái máy để làm được ngay việc <paramref name="id"/>: mọi việc phải làm trước và các việc đã thử xong là hoàn tất, riêng việc này làm từ đầu.</summary>
        public static System.Collections.Generic.List<SevenDays.Save.RepairTaskDto> ReadyFor(MachineState machine, string id, System.Collections.Generic.IEnumerable<string> done)
        {
            var finished = new System.Collections.Generic.HashSet<string>();
            void Finish(string task)
            {
                if (!finished.Add(task) || !machine.TryGetTask(task, out var t) || t.prerequisites == null) return;
                foreach (var p in t.prerequisites) Finish(p);
            }
            Finish(id);
            if (done != null) foreach (var d in done) Finish(d);
            finished.Remove(id);
            var list = new System.Collections.Generic.List<SevenDays.Save.RepairTaskDto>();
            foreach (var f in finished) list.Add(new SevenDays.Save.RepairTaskDto { Id = f, Status = (int)RepairStatus.Completed, EverCompleted = true, MaterialConsumed = true, PuzzleState = "" });
            return list;
        }

        /// <summary>Mỗi thứ còn thiếu một dòng, kèm chỗ kiếm.</summary>
        public static string Describe(System.Collections.Generic.IReadOnlyList<MachineState.Shortage> missing)
        {
            if (missing == null || missing.Count == 0) return string.Empty;
            var sb = new System.Text.StringBuilder("Cần có:");
            foreach (var m in missing)
            {
                sb.Append("\n• ").Append(m.Id);
                if (!m.IsBook) sb.Append(" (").Append(m.Have).Append('/').Append(m.Need).Append(')');
                string where = Where(m.Id);
                if (where.Length > 0) sb.Append(": ").Append(where);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Gợi ý ba bậc khi kẹt ở một việc sửa (GDD v3.4 §5.3): ngay khi làm sai thì nhắc trang sổ tay; sau 15 giây nêu quy tắc;
    /// sau 30 giây chỉ đúng chỗ. Đồng hồ gợi ý đếm từ lần sai đầu tiên của việc đang mở, về 0 khi đổi việc hoặc xong việc.
    /// </summary>
    public static class RepairHints
    {
        public const float RuleAfter = 15f, SpotAfter = 30f;

        public static int Level(bool failed, float secondsSinceFirstFail)
            => !failed ? 0 : secondsSinceFirstFail < RuleAfter ? 1 : secondsSinceFirstFail < SpotAfter ? 2 : 3;

        public static string Text(Data.RepairTaskEntry t, int level)
        {
            if (level <= 0) return string.Empty;
            string text = $"Gợi ý: xem sổ tay [M], trang “{t.title}”.";
            if (level >= 2 && !string.IsNullOrEmpty(t.hintRule)) text += "\nQuy tắc: " + t.hintRule;
            if (level >= 3 && !string.IsNullOrEmpty(t.hintSpot)) text += "\nChỗ cần làm: " + t.hintSpot;
            return text;
        }
    }

    /// <summary>R07 (GDD v3.4 §5.6): lắp ngược thứ tự lúc tháo R05, tức khóa chốt III, rồi II, rồi I.</summary>
    public static class CoreLockOrder
    {
        public static readonly int[] Order = { 2, 1, 0 };
        public const int Count = 3;

        /// <summary>Chốt kế tiếp phải bấm khi đã khóa <paramref name="locked"/> chốt.</summary>
        public static int Next(int locked) => locked >= 0 && locked < Count ? Order[locked] : -1;
    }
}
