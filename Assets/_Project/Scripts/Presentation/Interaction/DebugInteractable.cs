using UnityEngine;

namespace SevenDays.Presentation.Interaction
{
    /// <summary>Vật tương tác thử (sandbox/greybox): ghi log, có thể giả lập khóa.</summary>
    public sealed class DebugInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "E — Tương tác thử";
        [SerializeField] string message = "Đã tương tác.";
        [SerializeField] bool locked;
        [SerializeField] string lockedReason = "Chưa đủ điều kiện.";
        [SerializeField] Transform focusPoint;

        public int Count { get; private set; }

        public string Prompt => prompt;
        public Vector3 FocusPoint => focusPoint != null ? focusPoint.position : transform.position;

        public bool CanInteract(out string reason)
        {
            reason = locked ? lockedReason : string.Empty;
            return !locked;
        }

        public void Interact()
        {
            Count++;
            Debug.Log($"[DebugInteractable:{name}] {message} (lần {Count})", this);
        }
    }
}
