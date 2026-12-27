using System;

namespace SevenDays.Save
{
    /// <summary>Trạng thái một việc sửa trong save (GDD §11.5.D): TaskID, Status, EverCompleted, MaterialConsumed.</summary>
    [Serializable]
    public sealed class RepairTaskDto
    {
        public string Id = "";
        public int Status;               // RepairStatus (int, thứ tự enum ổn định)
        public bool EverCompleted;
        public bool MaterialConsumed;
        public int CurrentStep;          // bước thao tác dở (R05: số chốt đã mở)
        public string PuzzleState = ""; // trạng thái câu đố dở (R03: đã lắp + góc). Không chứa đáp án.
    }
}
