using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>
    /// Gốc của mọi dữ liệu thiết kế (bất biến lúc chạy). ID giữ đúng mã GDD.
    /// Tách khỏi runtime state và save data (ARCHITECTURE §1): Definition không bao giờ bị ghi khi chơi.
    /// </summary>
    public abstract class Definition : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField, TextArea] string designNote; // ghi chú nguồn GDD, không dùng khi chạy

        /// <summary>ID chuỗi (vd. "A01", "MAT01", "R05").</summary>
        public string Id => id;

        /// <summary>Hợp lệ nếu ID không rỗng và không có khoảng trắng đầu/cuối.</summary>
        public bool HasValidId => !string.IsNullOrEmpty(id) && id == id.Trim();

        protected virtual void OnValidate()
        {
            if (id != null) id = id.Trim();
        }
    }
}
