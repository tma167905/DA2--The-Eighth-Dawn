using System.Collections.Generic;
using UnityEngine;

namespace SevenDays.Core
{
    /// <summary>Một bảng tên nổi trên đầu nhân vật hoặc trên cửa. Alpha 0 = đang khuất hoặc quá xa.</summary>
    public sealed class WorldLabelEntry
    {
        public string Text = string.Empty;
        public Vector3 Position;
        public float Alpha;
    }

    /// <summary>Các bảng tên đang có trong khu; UI chỉ đọc và vẽ.</summary>
    public sealed class WorldLabelState
    {
        public readonly List<WorldLabelEntry> Entries = new List<WorldLabelEntry>();
    }
}
