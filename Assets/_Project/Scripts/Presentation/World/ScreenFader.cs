using System.Collections;
using UnityEngine;

namespace SevenDays.Presentation.World
{
    /// <summary>Màn mờ đen toàn màn hình (IMGUI, placeholder). Chạy theo thời gian thực, không phụ thuộc đồng hồ game.</summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] float duration = 0.35f;
        float _alpha;
        Texture2D _tex;

        public float Alpha => _alpha;

        void Awake()
        {
            _tex = new Texture2D(1, 1);
            _tex.SetPixel(0, 0, Color.black);
            _tex.Apply();
        }

        public IEnumerator FadeTo(float target)
        {
            float start = _alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                _alpha = Mathf.Lerp(start, target, t / duration);
                yield return null;
            }
            _alpha = target;
        }

        void OnGUI()
        {
            if (_alpha <= 0.001f) return;
            GUI.depth = -1000;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, _alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _tex);
            GUI.color = old;
        }

        void OnDestroy() { if (_tex != null) Destroy(_tex); }
    }
}
