namespace SevenDays.Core
{
    /// <summary>
    /// Máy làm nguội sau khi chạy thử R08 hỏng: lần đầu 60 giây, các lần sau 10 giây. Đếm bằng giây đồng hồ game
    /// (<see cref="TimeManager.ActiveSeconds"/>) nên dừng cùng đồng hồ. Không lưu: nạp save thì máy đã nguội.
    /// </summary>
    public sealed class CoolingTimer
    {
        public const float FirstSeconds = 60f, NextSeconds = 10f;

        float _readyAt;
        bool _used;

        public void Start(float now)
        {
            _readyAt = now + (_used ? NextSeconds : FirstSeconds);
            _used = true;
        }

        public float Remaining(float now) => System.Math.Max(0f, _readyAt - now);
    }
}
