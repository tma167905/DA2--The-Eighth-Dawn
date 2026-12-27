using System;
using UnityEngine;

namespace SevenDays.Data
{
    // ID kiểu mạnh bọc chuỗi, giữ ĐÚNG mã trong GDD. Serializable để dùng trong ScriptableObject/JSON.
    // Không phân biệt hoa/thường không được hỗ trợ: so sánh ordinal chính xác.

    /// <summary>Khu vực: BASE, A01, A02, A03 (GDD §3.1)</summary>
    [Serializable]
    public struct AreaId : IEquatable<AreaId>
    {
        [SerializeField] string value;
        public AreaId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(AreaId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is AreaId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(AreaId a, AreaId b) => a.Equals(b);
        public static bool operator !=(AreaId a, AreaId b) => !a.Equals(b);
    }

    /// <summary>Cờ tiến trình/thế giới (vd. A03Discovered, Q08Completed, A03Unlocked, MechanicalReady)</summary>
    [Serializable]
    public struct FlagId : IEquatable<FlagId>
    {
        [SerializeField] string value;
        public FlagId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(FlagId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is FlagId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(FlagId a, FlagId b) => a.Equals(b);
        public static bool operator !=(FlagId a, FlagId b) => !a.Equals(b);
    }

    /// <summary>Vật phẩm: MAT01–05, COM01–05, CON01–03, CRA01–06, AUX01–02, RARE01–04</summary>
    [Serializable]
    public struct ItemId : IEquatable<ItemId>
    {
        [SerializeField] string value;
        public ItemId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(ItemId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ItemId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(ItemId a, ItemId b) => a.Equals(b);
        public static bool operator !=(ItemId a, ItemId b) => !a.Equals(b);
    }

    /// <summary>Công thức CRA (CRA01…CRA06; CRA03-N/H)</summary>
    [Serializable]
    public struct RecipeId : IEquatable<RecipeId>
    {
        [SerializeField] string value;
        public RecipeId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(RecipeId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is RecipeId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(RecipeId a, RecipeId b) => a.Equals(b);
        public static bool operator !=(RecipeId a, RecipeId b) => !a.Equals(b);
    }

    /// <summary>Công cụ TOOL01–06</summary>
    [Serializable]
    public struct ToolId : IEquatable<ToolId>
    {
        [SerializeField] string value;
        public ToolId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(ToolId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ToolId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(ToolId a, ToolId b) => a.Equals(b);
        public static bool operator !=(ToolId a, ToolId b) => !a.Equals(b);
    }

    /// <summary>Sách BOOK01–03 (+ BASE-DATA)</summary>
    [Serializable]
    public struct BookId : IEquatable<BookId>
    {
        [SerializeField] string value;
        public BookId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(BookId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is BookId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(BookId a, BookId b) => a.Equals(b);
        public static bool operator !=(BookId a, BookId b) => !a.Equals(b);
    }

    /// <summary>Manh mối CL01–CL07 / mảnh bí ẩn L01–L03</summary>
    [Serializable]
    public struct ClueId : IEquatable<ClueId>
    {
        [SerializeField] string value;
        public ClueId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(ClueId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ClueId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(ClueId a, ClueId b) => a.Equals(b);
        public static bool operator !=(ClueId a, ClueId b) => !a.Equals(b);
    }

    /// <summary>Nhiệm vụ/câu đố Q01–Q12</summary>
    [Serializable]
    public struct QuestId : IEquatable<QuestId>
    {
        [SerializeField] string value;
        public QuestId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(QuestId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is QuestId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(QuestId a, QuestId b) => a.Equals(b);
        public static bool operator !=(QuestId a, QuestId b) => !a.Equals(b);
    }

    /// <summary>Công việc sửa chữa R01–R24</summary>
    [Serializable]
    public struct TaskId : IEquatable<TaskId>
    {
        [SerializeField] string value;
        public TaskId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(TaskId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is TaskId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(TaskId a, TaskId b) => a.Equals(b);
        public static bool operator !=(TaskId a, TaskId b) => !a.Equals(b);
    }

    /// <summary>NPC01–NPC05</summary>
    [Serializable]
    public struct NpcId : IEquatable<NpcId>
    {
        [SerializeField] string value;
        public NpcId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(NpcId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is NpcId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(NpcId a, NpcId b) => a.Equals(b);
        public static bool operator !=(NpcId a, NpcId b) => !a.Equals(b);
    }

    /// <summary>Nút hội thoại (DialogueID)</summary>
    [Serializable]
    public struct DialogueId : IEquatable<DialogueId>
    {
        [SerializeField] string value;
        public DialogueId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(DialogueId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is DialogueId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(DialogueId a, DialogueId b) => a.Equals(b);
        public static bool operator !=(DialogueId a, DialogueId b) => !a.Equals(b);
    }

    /// <summary>Sự kiện ngày (DayEventID)</summary>
    [Serializable]
    public struct EventId : IEquatable<EventId>
    {
        [SerializeField] string value;
        public EventId(string value) { this.value = value; }
        public string Value => value ?? string.Empty;
        public bool IsEmpty => string.IsNullOrEmpty(value);
        public bool Equals(EventId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is EventId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value;
        public static bool operator ==(EventId a, EventId b) => a.Equals(b);
        public static bool operator !=(EventId a, EventId b) => !a.Equals(b);
    }

}
