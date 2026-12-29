using System;
using System.Collections.Generic;
using SevenDays.Data;

namespace SevenDays.Core
{
    /// <summary>
    /// Cờ thế giới runtime (cửa mở, lối tắt, điểm đến mở khóa, đã nhặt…). Tập cờ GỐC; trạng thái dẫn xuất
    /// (khóa/mở…) tính lại từ cờ, không cộng dồn (GDD §7, §11.5.B). Thuần C#. Tên cờ do từng hệ thống định nghĩa
    /// theo GDD (vd. A03Discovered, Q08Completed, A03Unlocked); lớp này không áp đặt danh sách.
    /// Lưu/nạp qua Snapshot/Restore (DTO riêng ở S5.7).
    /// </summary>
    public sealed class WorldState
    {
        readonly HashSet<string> _flags = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>(cờ, giá trị mới). Chỉ bắn khi giá trị thật sự đổi.</summary>
        public event Action<FlagId, bool> Changed;

        public int Count => _flags.Count;

        public bool IsSet(FlagId flag) => !flag.IsEmpty && _flags.Contains(flag.Value);

        public bool AllSet(IEnumerable<FlagId> flags)
        {
            if (flags == null) return true;
            foreach (var f in flags) if (!IsSet(f)) return false;
            return true;
        }

        /// <summary>Đặt cờ (idempotent). true nếu cờ vừa mới được đặt.</summary>
        public bool Set(FlagId flag)
        {
            if (flag.IsEmpty || !_flags.Add(flag.Value)) return false;
            Changed?.Invoke(flag, true);
            return true;
        }

        /// <summary>Gỡ cờ (hiếm: chỉ cho cờ tạm). true nếu cờ đang đặt.</summary>
        public bool Clear(FlagId flag)
        {
            if (flag.IsEmpty || !_flags.Remove(flag.Value)) return false;
            Changed?.Invoke(flag, false);
            return true;
        }

        /// <summary>Gom các cờ có tiền tố này vào <paramref name="into"/>.</summary>
        public void Collect(string prefix, List<string> into)
        {
            foreach (var f in _flags) if (f.StartsWith(prefix, StringComparison.Ordinal)) into.Add(f);
        }

        /// <summary>Bản chụp sắp xếp ổn định để lưu.</summary>
        public List<string> Snapshot()
        {
            var list = new List<string>(_flags);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        /// <summary>Thay toàn bộ cờ (Load). Không bắn Changed từng cờ — người gọi tự làm mới hệ thống phụ thuộc.</summary>
        public void Restore(IEnumerable<string> flags)
        {
            _flags.Clear();
            if (flags == null) return;
            foreach (var f in flags) if (!string.IsNullOrEmpty(f)) _flags.Add(f);
        }
    }
}
