using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>
    /// Cấu hình Player + Camera. GIÁ TRỊ TẠM (GDD chưa quy định — DECISIONS D-012), chỉnh trong asset.
    /// </summary>
    [CreateAssetMenu(menuName = "SevenDays/Config/Player", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("Di chuyển")]
        public float walkSpeed = 4f;               // m/s
        public float acceleration = 20f;           // m/s^2
        public float turnSharpness = 14f;          // quay mặt theo hướng đi
        public float gravity = -25f;

        [Header("Camera khám phá (góc nhìn thứ ba)")]
        public float cameraDistance = 4f;
        public float cameraMinDistance = 0.6f;
        public float cameraCollisionRadius = 0.25f;
        public float fov = 60f;
        public float lookSensitivity = 0.12f;      // độ/pixel chuột
        public float minPitch = -20f;
        public float maxPitch = 60f;
        public float cameraFollowSharpness = 18f;

        [Header("Camera cố định (Anchored — sửa chữa/xem cận cảnh, GDD §9.4)")]
        public float anchoredFov = 55f;
        public float blendSeconds = 0.8f;          // GDD: vào/thoát < 1,5 s

        [Header("Tương tác (E)")]
        public float interactRange = 2.2f;
        public float interactHalfAngle = 75f;      // độ, so với hướng mặt nhân vật
    }
}
