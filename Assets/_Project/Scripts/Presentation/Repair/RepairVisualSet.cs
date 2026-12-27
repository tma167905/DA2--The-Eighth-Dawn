using UnityEngine;

namespace SevenDays.Presentation.Repair
{
    /// <summary>
    /// Tham chiếu hình ảnh cho workspace sửa chữa (kit RepairKit M01–M06 / R01–R24). Chỉ hiển thị: logic ở Core.MachineState.
    /// Dựng bởi menu SevenDays/Art/Repair Workspace Visuals; để trống thì puzzle dùng primitive như trước.
    /// </summary>
    public sealed class RepairVisualSet : ScriptableObject
    {
        public GameObject[] backplates = new GameObject[6];   // M01..M06
        public GameObject[] taskParts = new GameObject[24];   // R01..R24
        public GameObject latch, axle, bin;
        public float boardScale = 0.4f;
        public float previewScale = 0.55f;
        public Vector3 boardOffset = Vector3.zero;            // dời cả workspace so với SnapPoint (về phía camera: z âm)

        public GameObject Backplate(string moduleId) => At(backplates, moduleId);
        public GameObject Part(string taskId) => At(taskParts, taskId);

        static GameObject At(GameObject[] arr, string id)
        {
            if (arr == null || id == null || id.Length < 2 || !int.TryParse(id.Substring(1), out int n)) return null;
            return n >= 1 && n <= arr.Length ? arr[n - 1] : null;
        }
    }
}
