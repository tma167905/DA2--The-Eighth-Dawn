using System;
using System.Collections.Generic;

namespace SevenDays.Core
{
    /// <summary>
    /// Ngăn xếp trạng thái: nền (Playing/Repair/…) + các lớp phủ (đọc, pause, thoại…).
    /// Đóng lớp phủ → trở về trạng thái trước (GDD §11.4). Sau Ended không nhận thay đổi nào nữa
    /// ("Ending > mọi thứ"). Lớp thuần C#, không phụ thuộc Unity.
    /// </summary>
    public sealed class GameStateStack
    {
        readonly List<GameState> _stack = new List<GameState>();

        public GameStateStack(GameState initial = GameState.Boot)
        {
            _stack.Add(initial);
        }

        public GameState Current => _stack[_stack.Count - 1];
        public int Depth => _stack.Count;
        public bool IsEnded => _stack[0] == GameState.Ended || Current == GameState.Ended;

        /// <summary>(trước, sau). Chỉ bắn khi Current thật sự đổi.</summary>
        public event Action<GameState, GameState> Changed;

        /// <summary>Đặt trạng thái nền, xóa mọi lớp phủ. Ended là trạng thái cuối, không thoát được.</summary>
        public bool SetBase(GameState state)
        {
            if (IsEnded) return false;
            var prev = Current;
            _stack.Clear();
            _stack.Add(state);
            Raise(prev);
            return true;
        }

        /// <summary>Chồng lớp phủ. Trả false nếu đã Ended hoặc trạng thái đó không phải lớp phủ.</summary>
        public bool Push(GameState overlay)
        {
            if (IsEnded || !GameStateRules.IsOverlay(overlay)) return false;
            var prev = Current;
            _stack.Add(overlay);
            Raise(prev);
            return true;
        }

        /// <summary>Gỡ lớp phủ trên cùng (chỉ khi đúng loại mong đợi). Không gỡ trạng thái nền.</summary>
        public bool Pop(GameState expected)
        {
            if (_stack.Count <= 1 || Current != expected) return false;
            var prev = Current;
            _stack.RemoveAt(_stack.Count - 1);
            Raise(prev);
            return true;
        }

        /// <summary>
        /// Gỡ lớp phủ <paramref name="overlay"/> gần đỉnh nhất dù nó không ở trên cùng (hai hệ thống đẩy lớp phủ độc lập,
        /// vd. Loading và Cutscene, có thể kết thúc theo thứ tự bất kỳ). Không gỡ trạng thái nền.
        /// </summary>
        public bool Remove(GameState overlay)
        {
            for (int i = _stack.Count - 1; i >= 1; i--)
            {
                if (_stack[i] != overlay) continue;
                var prev = Current;
                _stack.RemoveAt(i);
                Raise(prev);
                return true;
            }
            return false;
        }

        public bool Contains(GameState state) => _stack.Contains(state);

        void Raise(GameState prev)
        {
            var now = Current;
            if (now != prev) Changed?.Invoke(prev, now);
        }
    }
}
