namespace SevenDays.Core
{
    /// <summary>Quy tắc thuần theo trạng thái (không giữ state). GDD §2.3, §11.4.</summary>
    public static class GameStateRules
    {
        /// <summary>Đồng hồ ngày đêm/mẻ nền chạy 1× hay dừng 0×.</summary>
        public static bool IsClockRunning(GameState state)
        {
            switch (state)
            {
                case GameState.Playing:
                case GameState.Repair:
                case GameState.Activation:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Ngữ cảnh input tương ứng. Playing → di chuyển; lớp tương tác → chỉ chuột/phím UI; còn lại khóa.</summary>
        public static InputContext InputContextFor(GameState state)
        {
            switch (state)
            {
                case GameState.Playing:
                    return InputContext.Exploration;
                case GameState.Repair:
                case GameState.Activation:
                case GameState.Paused:
                case GameState.Reading:
                case GameState.Dialogue:
                case GameState.Ended:
                    return InputContext.Interaction;
                default:
                    return InputContext.Blocked; // Boot, Cutscene, Loading, Resolving
            }
        }

        /// <summary>Lớp phủ (đọc/pause/thoại…) có thể chồng lên trạng thái nền.</summary>
        public static bool IsOverlay(GameState state)
        {
            return state == GameState.Paused || state == GameState.Reading || state == GameState.Dialogue
                   || state == GameState.Cutscene || state == GameState.Loading;
        }
    }
}
