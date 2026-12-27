using System;
using System.Collections.Generic;

namespace SevenDays.Data
{
    /// <summary>
    /// Tra cứu Definition theo ID. Phát hiện ID rỗng/trùng khi nạp (lỗi dữ liệu thiết kế phải lộ sớm).
    /// Plain C#, nạp từ danh sách (SO kéo thả vào catalog) ở Bootstrap.
    /// </summary>
    public sealed class DefinitionRegistry<T> where T : Definition
    {
        readonly Dictionary<string, T> _byId = new Dictionary<string, T>(StringComparer.Ordinal);

        public int Count => _byId.Count;

        /// <summary>Nạp danh sách; trả về danh sách lỗi (rỗng = tốt). Mục lỗi bị bỏ qua.</summary>
        public List<string> Load(IEnumerable<T> definitions)
        {
            var errors = new List<string>();
            _byId.Clear();
            if (definitions == null) return errors;
            foreach (var d in definitions)
            {
                if (d == null) { errors.Add("Definition null trong danh sách."); continue; }
                if (!d.HasValidId) { errors.Add($"ID không hợp lệ: '{d.name}'."); continue; }
                if (_byId.ContainsKey(d.Id)) { errors.Add($"ID trùng: '{d.Id}' ({d.name})."); continue; }
                _byId.Add(d.Id, d);
            }
            return errors;
        }

        public bool TryGet(string id, out T definition) => _byId.TryGetValue(id ?? string.Empty, out definition);

        public T Get(string id)
        {
            if (TryGet(id, out var d)) return d;
            throw new KeyNotFoundException($"Không có {typeof(T).Name} với ID '{id}'.");
        }

        public IEnumerable<T> All => _byId.Values;
    }
}
