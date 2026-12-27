using UnityEngine;

namespace SevenDays.Presentation.CameraSystem
{
    // The untagged preview camera yields to the gameplay camera when a map is loaded additively.
    [RequireComponent(typeof(Camera))]
    public sealed class StandaloneAreaCamera : MonoBehaviour
    {
        void Awake()
        {
            if (Camera.main != null)
                gameObject.SetActive(false);
        }
    }
}
