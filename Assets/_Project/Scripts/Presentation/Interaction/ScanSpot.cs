using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>Điểm quan sát/quét (placeholder S3.4): phát <see cref="ScanPerformed"/>; Knowledge/Quest xử lý ở GĐ6.</summary>
    public sealed class ScanSpot : MonoBehaviour, IInteractable
    {
        [SerializeField] string spotId = "";
        [SerializeField] string prompt = "E — Quan sát";
        [SerializeField, TextArea] string[] readings = new string[0];   // vd. "Độ dẫn: 45 (đơn vị giả lập)" — số liệu thô, không gắn nhãn đạt
        EventBus _bus;
        ScanLog _log;

        public string Prompt => prompt;
        public Vector3 FocusPoint => transform.position;

        void Start() { if (GameContext.Services != null) { GameContext.Services.TryGet(out _bus); GameContext.Services.TryGet(out _log); } }

        public bool CanInteract(out string reason) { reason = string.Empty; return true; }
        public void Interact()
        {
            if (_log != null) foreach (var r in readings) _log.Add(spotId, r);
            _bus?.Publish(new ScanPerformed(spotId));
        }
    }
}
