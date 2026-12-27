namespace SevenDays.Core
{
    /// <summary>
    /// Tên bộ phận người chơi nhìn thấy trên cỗ máy liền khối. Mã mô-đun M01–M06 của GDD vẫn dùng trong dữ liệu,
    /// nhưng màn hình chỉ hiện tên bộ phận.
    /// </summary>
    public static class MachineParts
    {
        public static string Name(string moduleId)
        {
            switch (moduleId)
            {
                case "M01": return "Cụm bánh răng";
                case "M02": return "Lõi năng lượng";
                case "M03": return "Bộ dây truyền dẫn";
                case "M04": return "Nồi làm mát";
                case "M05": return "Bảng điều khiển";
                case "M06": return "Đồng hồ định vị";
                default: return moduleId ?? string.Empty;
            }
        }

        /// <summary>Tên viết thường để ghép vào câu ("Sửa lõi năng lượng").</summary>
        public static string Lower(string moduleId) => Name(moduleId).ToLowerInvariant();
    }
}
