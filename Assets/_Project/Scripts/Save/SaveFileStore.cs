using System;
using System.IO;
using UnityEngine;

namespace SevenDays.Save
{
    /// <summary>
    /// Ghi/đọc file save an toàn (S5.7): ghi vào .tmp → kiểm đọc lại → đổi tên (giữ bản cũ thành .bak). Hỏng/tắt đột ngột
    /// giữa chừng không để trạng thái nửa vời: file chính luôn là bản đầy đủ cũ hoặc mới; đọc hỏng thì lùi về .bak.
    /// Đường dẫn do người gọi truyền (test dùng thư mục tạm).
    /// </summary>
    public sealed class SaveFileStore
    {
        readonly string _path;
        string Tmp => _path + ".tmp";
        string Bak => _path + ".bak";

        public SaveFileStore(string path) { _path = path; }
        public string Path => _path;
        public bool Exists => File.Exists(_path) || File.Exists(Bak);

        /// <summary>Có bản lưu đọc được (file chính hoặc .bak). File còn đó nhưng hỏng/phiên bản lạ thì false.</summary>
        public bool HasValid => Read() != null;

        public bool Write(SaveData data)
        {
            try
            {
                data.Version = SaveData.CurrentVersion;
                data.SavedAtUtc = DateTime.UtcNow.ToString("o");
                string json = JsonUtility.ToJson(data);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path) ?? ".");
                File.WriteAllText(Tmp, json);
                if (Parse(File.ReadAllText(Tmp)) == null) { SafeDelete(Tmp); return false; }   // kiểm đọc lại trước khi thay
                if (File.Exists(_path)) File.Copy(_path, Bak, true);
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(Tmp, _path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[SaveFileStore] Ghi thất bại: " + e.Message);
                SafeDelete(Tmp);
                return false;
            }
        }

        public SaveData Read()
        {
            var d = TryRead(_path);
            if (d != null) return d;
            return TryRead(Bak);
        }

        public void Delete() { SafeDelete(_path); SafeDelete(Bak); SafeDelete(Tmp); }

        static SaveData TryRead(string file)
        {
            try { return File.Exists(file) ? Parse(File.ReadAllText(file)) : null; }
            catch { return null; }
        }

        static SaveData Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(json);
                if (d == null || d.Version < 1 || d.Version > SaveData.CurrentVersion) return null;   // phiên bản mới hơn: từ chối thay vì đọc sai
                if (d.Day < 1 || d.Day > 7) return null;
                return d;
            }
            catch { return null; }
        }

        static void SafeDelete(string f) { try { if (File.Exists(f)) File.Delete(f); } catch { } }
    }
}
