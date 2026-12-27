using UnityEngine;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Gắn trên hình cái bàn nhật ký: kéo bàn đi đâu thì hộp va chạm và vùng đọc nhật ký (đích của mũi tên dẫn đường) theo tới đó.
    /// Các điểm "GuidePoint…" chỉ lối lên sàn cỗ máy nên đứng yên, và chỉ bật khi bàn đặt trên sàn đó.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Renderer))]
    public sealed class DiaryDeskLink : MonoBehaviour
    {
        /// <summary>Đáy vật cao hơn mức này là đang đặt trên sàn cỗ máy, thấp hơn là dưới đất.</summary>
        public const float DeckMin = 0.15f;

        [SerializeField] Transform desk;
        [SerializeField] Transform diary;

        void OnEnable() => Sync();

        void Update()
        {
            if (Application.isPlaying || !transform.hasChanged) return;
            Sync();
        }

        public void Sync()
        {
            transform.hasChanged = false;
            if (desk == null || diary == null) return;
            var b = GetComponent<Renderer>().bounds;
            var deskAt = new Vector3(b.center.x, b.min.y + b.size.y * 0.33f, b.center.z);
            var deskSize = new Vector3(b.size.x * 0.85f, b.size.y * 0.66f, b.size.z * 0.85f);
            var diaryAt = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z);
            bool onDeck = b.min.y > DeckMin;

            if ((desk.position - deskAt).sqrMagnitude > 1e-6f || (desk.localScale - deskSize).sqrMagnitude > 1e-6f)
            {
                desk.position = deskAt; desk.localScale = deskSize;
                Changed(desk);
            }
            Vector3 move = diaryAt - diary.position;
            bool moved = move.sqrMagnitude > 1e-6f;
            if (moved) { diary.position = diaryAt; Changed(diary); }
            foreach (Transform child in diary)
            {
                if (!child.name.StartsWith("GuidePoint")) continue;
                if (moved) { child.position -= move; Changed(child); }
                if (child.gameObject.activeSelf != onDeck) { child.gameObject.SetActive(onDeck); Changed(child.gameObject); }
            }
        }

        static void Changed(Object o)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(o);
#endif
        }
    }
}
