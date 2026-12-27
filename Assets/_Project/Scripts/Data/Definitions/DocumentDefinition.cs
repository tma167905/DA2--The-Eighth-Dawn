using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Một trang giấy. requiredFlag khác rỗng: chỉ hiện sau khi cờ đó bật (các trang bị xé).</summary>
    [Serializable] public struct DocumentPage { public string heading; public string body; public string requiredFlag;
        /// <summary>Chỗ bị xé: nằm bên phải, vẽ trên hình sổ rách (chỉ dùng cho tài liệu dạng sổ).</summary>
        public bool torn;
        /// <summary>Hình minh họa nằm dưới tiêu đề trang (chỉ dùng cho tài liệu dạng sổ); trống = trang toàn chữ.</summary>
        public Texture2D figure; }

    /// <summary>Tài liệu lật trang được: nhật ký, trang rời, sổ khách (GDD v3.4 chương 7). Dữ liệu thiết kế bất biến.</summary>
    [CreateAssetMenu(menuName = "SevenDays/Document", fileName = "Doc_")]
    public sealed class DocumentDefinition : Definition
    {
        [SerializeField] string title = "";
        [SerializeField] string readFlag = "";      // bật khi lật tới trang cuối
        [SerializeField] string closingLine = "";   // câu tự nhủ khi đóng sau lần đọc hết đầu tiên
        [SerializeField] DocumentPage[] pages = new DocumentPage[0];
        [SerializeField] Texture2D background;   // nền giấy; trống = màu giấy mặc định
        [SerializeField] Font font;              // chữ viết tay; trống = font mặc định

        [SerializeField] Texture2D book;         // sổ mở hai trang; trống = tờ giấy rời
        [SerializeField] Texture2D bookTorn;     // sổ có mấy trang bị xé
        [SerializeField] Texture2D bookPage;     // riêng hai mặt giấy của sổ, dùng khi lật

        [SerializeField, TextArea] string bagNote = "";   // lời tả trong túi đồ
        [SerializeField] int textSize;           // cỡ chữ của trang sổ; 0 = cỡ của nhật ký

        /// <summary>Lời tả khi chọn trong túi đồ; trống = lời tả của nhật ký và các trang rời.</summary>
        public string BagNote => bagNote;
        public int TextSize => textSize;
        public bool IsBook => book != null;
        public Texture2D Book => book;
        public Texture2D BookTorn => bookTorn != null ? bookTorn : book;
        public Texture2D BookPage => bookPage != null ? bookPage : book;
        public string Title => title;
        public string ReadFlag => readFlag;
        public string ClosingLine => closingLine;
        public DocumentPage[] Pages => pages ?? new DocumentPage[0];
        public Texture2D Background => background;
        public Font Font => font;

#if UNITY_EDITOR
        /// <summary>Chỉ dùng bởi builder trong Editor để nạp dữ liệu.</summary>
        public void EditorSet(string id, string newTitle, string flag, string closing, DocumentPage[] list)
        {
            var so = new UnityEditor.SerializedObject(this);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            title = newTitle; readFlag = flag; closingLine = closing; pages = list;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>Chỉ dùng bởi builder trong Editor để gán nền và font.</summary>
        public void EditorSetLook(Texture2D paper, Font hand)
        {
            background = paper; font = hand;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>Chỉ dùng bởi builder trong Editor để đổi tài liệu thành quyển sổ lật được.</summary>
        public void EditorSetBook(Texture2D open, Texture2D torn, Texture2D page)
        {
            book = open; bookTorn = torn; bookPage = page;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        /// <summary>Chỉ dùng bởi builder trong Editor: sách hướng dẫn có lời tả riêng và cỡ chữ nhỏ hơn nhật ký.</summary>
        public void EditorSetGuide(string note, int size)
        {
            bagNote = note; textSize = size;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
