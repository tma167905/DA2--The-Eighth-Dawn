using System;
using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>
    /// Sổ đăng ký dịch vụ của một phiên chơi (composition root). Plain C#, không static.
    /// Điểm truy cập duy nhất nằm ở GameRoot (Presentation). Dùng để nối dịch vụ ở khởi tạo,
    /// ưu tiên truyền phụ thuộc qua tham chiếu thay vì tra cứu tùy tiện.
    /// </summary>
    public sealed class ServiceRegistry
    {
        readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            _services[typeof(T)] = service;
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var obj)) { service = (T)obj; return true; }
            service = null;
            return false;
        }

        public T Get<T>() where T : class
        {
            if (TryGet<T>(out var s)) return s;
            throw new InvalidOperationException($"Dịch vụ chưa đăng ký: {typeof(T).Name}");
        }

        public bool Unregister<T>() where T : class => _services.Remove(typeof(T));

        public void Clear() => _services.Clear();
    }
}
