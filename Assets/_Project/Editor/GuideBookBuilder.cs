using SevenDays.Core;
using SevenDays.Data;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Ba cuốn sách hướng dẫn dạng quyển lật trang (GDD v3.4 §5.2–5.3): dùng lại hình quyển sổ của nhật ký và hình vật phẩm sẵn có.
    /// Chỉ tạo Doc_BOOK01–03, gắn vào Book_BOOK01/02 và StoryCatalog; không mở và không sửa scene nào. Menu: SevenDays/Build/Sách hướng dẫn.
    /// </summary>
    public static class GuideBookBuilder
    {
        const string Folder = "Assets/_Project/Data/Books", Catalog = "Assets/_Project/Data/Story/StoryCatalog.asset";
        const int TextSize = 22;

        [MenuItem("SevenDays/Build/Sách hướng dẫn")]
        public static void Build()
        {
            var docs = new[] { Ensure("BOOK01"), Ensure("BOOK02"), Ensure("BOOK03") };
            foreach (var d in docs)
            {
                var book = AssetDatabase.LoadAssetAtPath<BookDefinition>($"{Folder}/Book_{d.Id}.asset");
                if (book == null) continue;   // sách về đá do Rowan đưa, không có trên giá
                var so = new SerializedObject(book);
                so.FindProperty("document").objectReferenceValue = d;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(book);
            }
            AssetDatabase.LoadAssetAtPath<StoryCatalog>(Catalog)?.EditorSetGuideBooks(docs);
            AssetDatabase.SaveAssets();
            Debug.Log("[SevenDays] Đã dựng ba cuốn sách hướng dẫn.");
        }

        public static DocumentDefinition Ensure(string id)
        {
            string path = $"{Folder}/Doc_{id}.asset";
            var doc = AssetDatabase.LoadAssetAtPath<DocumentDefinition>(path);
            if (doc == null) { doc = ScriptableObject.CreateInstance<DocumentDefinition>(); AssetDatabase.CreateAsset(doc, path); }
            switch (id)
            {
                case "BOOK01":
                    // Lật tới phụ lục ở trang cuối thì ghi mảnh L01.
                    doc.EditorSet(id, "sổ tay vật liệu và cơ khí", "Clue_L01", "", new[]
                    {
                        P("Chọn kim loại", "Đừng tin màu sáng hay cái tên của tấm kim loại. Hãy đo độ cứng rồi mới dùng.\n\nChi tiết máy cần độ cứng từ " + AlloyTest.MinStrength + " đến " + AlloyTest.MaxStrength + ".\n• Dưới " + AlloyTest.MinStrength + ": mềm, dễ cong.\n• Trên " + AlloyTest.MaxStrength + ": giòn, dễ nứt.", "04_Items/MAT01"),
                        P("Tự làm chi tiết", "Làm trên bàn gia công:\n• Bánh răng: 1 hợp kim thô\n• Tấm kết cấu: 2 hợp kim thô\n\nLàm kỹ thì lâu hơn, nhưng lúc lắp dễ khớp hơn.", "04_Items/CRA02"),
                        P(RepairSymptoms.Heading, RepairSymptoms.For("M01")),
                        P("Lắp cho đúng", "• Bánh răng: xoay cho răng ăn khớp, lệch không quá 5°.\n• Đường nứt: hàn chậm tay, kín hết mới thôi.\n• Tấm kết cấu: hàn xong mới đậy, siết đủ bốn ốc.\n• Dầu: chỉ tra vào chỗ có chuyển động quay."),
                        P("Phụ lục", "Ký hiệu vân hợp kim trên bản đồ cũ trùng với dấu của mạng quan trắc."),
                    });
                    doc.EditorSetGuide("Sách mượn ở thư viện: chọn kim loại, làm chi tiết và sửa cụm bánh răng.", TextSize);
                    break;
                case "BOOK02":
                    doc.EditorSet(id, "sổ tay bảng điều khiển", "Read_BOOK02", "", new[]
                    {
                        P("Con chip", "Ba con chip cùng hình, cùng màu. Bảng chỉ nghe con nói đúng thứ tiếng của nó, và còn nguyên vẹn.\n\n• Đúng giao thức C2.\n• Không bị cháy.\n• Chấm trên chip trùng chấm ở góc đế.", "04_Items/COM04"),
                        P("Sáu công tắc", "1. A bật.\n2. B và C khác trạng thái.\n3. D giống B.\n4. F giống A.\n5. Đúng bốn công tắc bật.", "05_Papers/BOOK02_Fig"),
                        P(RepairSymptoms.Heading, RepairSymptoms.For("M05")),
                        P("Khởi động bảng", "• Vặn núm về khoảng " + ControlRules.KnobTarget + ".\n• Bấm đủ ba ký hiệu: ○ đi sau △, □ đi sau ○.\n• Chạy thử, đợi 5 giây cho màn hình sáng hẳn."),
                        P("", "(Một mẩu giấy kẹp giữa hai trang, nét chữ rất quen.)", "05_Papers/Note_E"),
                    });
                    doc.EditorSetGuide("Sách lấy từ kho sau xưởng: chip, công tắc và cách khởi động bảng điều khiển.", TextSize);
                    break;
                default:
                    doc.EditorSet(id, "sách về đá năng lượng", "Read_BOOK03", "", new[]
                    {
                        P("Bãi đá sau làng", "Đêm xuống đá tự sáng. Ban ngày đá ngủ, phải đánh thức rồi đợi một lúc mới đo được.\n\nViên sáng nhất chưa chắc là viên tốt nhất.", "04_Items/MAT04"),
                        P("Hai con số", "Đo đá thì nhìn cả hai số:\n• Năng lượng: từ " + CrystalSamples.MinEnergy + " đến " + CrystalSamples.MaxEnergy + ". Ít quá máy không chạy, nhiều quá thì cháy.\n• Ổn định: từ " + CrystalSamples.MinStability + " trở lên.\n\nThiếu một trong hai thì trả đá về bãi."),
                        P(RepairSymptoms.Heading, RepairSymptoms.For("M02")),
                        P("Mài và lắp", "• Mài đủ ba mặt, tới khi viền đá sáng đều.\n• Đặt lõi vào vỏ trước, khóa chốt sau.\n• Lúc tháo mở chốt theo thứ tự nào thì lúc lắp khóa ngược lại thứ tự đó.", "04_Items/CRA05"),
                        P("Giữ lõi cân bằng", "Tăng P thì mạnh hơn nhưng nóng lên. Tăng K thì nguội đi, nhưng K lệch xa quá thì lõi mất ổn định.\n\nCần đủ ba điều:\n• P từ " + CalibrationRules.PRequired + "\n• Nhiệt từ " + CalibrationRules.HMin + " đến " + CalibrationRules.HMax + "\n• Ổn định từ " + CalibrationRules.SMin),
                    });
                    doc.EditorSetGuide("Sách chép tay của người làng, Rowan đưa: chọn đá, mài lõi và giữ lõi cân bằng.", TextSize);
                    break;
            }
            doc.EditorSetLook(null, AssetDatabase.LoadAssetAtPath<Font>(UiArtImporter.FontFolder + "/PatrickHand-Regular.ttf"));
            doc.EditorSetBook(UiArtImporter.Texture("05_Papers/Diary_Book"), null, UiArtImporter.Texture("05_Papers/Diary_Page"));
            return doc;
        }

        static DocumentPage P(string heading, string body, string figure = null)
            => new DocumentPage { heading = heading, body = body, requiredFlag = "", figure = figure != null ? UiArtImporter.Texture(figure) : null };
    }
}
