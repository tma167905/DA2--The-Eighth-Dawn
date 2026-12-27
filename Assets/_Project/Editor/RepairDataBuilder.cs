using System.Collections.Generic;
using SevenDays.Data;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Dựng RepairCatalog 24 việc R01–R24 từ GDD §6.3–6.10, §11.5 (trọng số đơn vị 0,01 %: M01/M03/M05 mỗi việc 375; M02 625; M04 250; M06 300/300/600/800).
    /// GDD v3.4: 12 việc phải làm ở M01, M02, M05; M03, M04, M06 đã sửa sẵn.
    /// Tên việc/mô tả thao tác chép từ cột "Công việc và thao tác"; mã vật phẩm theo cột "Vật phẩm / Kiến thức".
    /// </summary>
    internal static class RepairDataBuilder
    {
        public const string Path = "Assets/_Project/Data/Repair/RepairCatalog.asset";

        static RepairRequirement I(string item, int n = 1, bool consumed = true, string variant = "") => new RepairRequirement { item = item, amount = n, consumed = consumed, variant = variant };

        static RepairTaskEntry T(string id, string module, int level, int w, string title, string manual, string[] pre, RepairRequirement[] items, params string[] books)
            => new RepairTaskEntry { id = id, module = module, level = level, weightUnits = w, title = title, manual = manual, prerequisites = pre ?? new string[0], items = items ?? new RepairRequirement[0], books = books };

        static string[] P(params string[] a) => a;

        static RepairTaskEntry Gives(this RepairTaskEntry t, string item) { t.output = item; return t; }

        static readonly Dictionary<string, (string rule, string spot)> Hints = new Dictionary<string, (string, string)>
        {
            ["R05"] = ("Tháo theo thứ tự I → II → III, chốt mở hết mới kéo được lõi.", "Bắt đầu từ chốt I ở trên cùng, rồi hai chốt dưới; sau đó kéo lõi sang khay bên phải."),
            ["R17"] = ("Tháo công tắc hỏng trước, rồi mới lắp công tắc mới vào đúng chỗ trống.", "Hai công tắc cháy sém là hai cái màu đất nung; kéo công tắc mới vào hai đế đó."),
            ["R03"] = ("Bánh răng phải nằm trên trục và lệch góc không quá 5°.", "Kéo bánh răng nhỏ vào trục trống cạnh bánh răng lớn, giữ chuột trên nó và xoay cho vạch cam trùng vạch xanh."),
            ["R02"] = ("Mối hàn phải phủ kín đường nứt.", "Ghép hai nửa tấm vào khung bên phải, rồi giữ chuột rà chậm qua từng đoạn nứt còn màu cam."),
            ["R01"] = ("Tấm phải khớp khung, lệch không quá 5 điểm, rồi siết đủ bốn ốc.", "Kéo tấm vào khung bên phải; bấm bốn ốc ở bốn góc, rồi bấm THỬ."),
            ["R18"] = ("Chip đúng giao thức C2, không cháy, chấm chân số 1 khớp chấm trên đế.", "Mở nắp, gỡ chip phồng, chọn chip C2 còn tốt, xoay tới khi chấm trùng góc trên trái rồi kéo vào đế."),
            ["R19"] = ("Năm luật trong sổ tay bảng điều khiển; công tắc E bị chập nên phải để tắt.", "Bật A, B, D, F; để C và E tắt."),
            ["R20"] = ("Núm trong khoảng 45–55; ○ đi sau △, □ đi sau ○.", "Vặn núm về 50, bấm △ rồi ○ rồi □, Enter."),
            ["R04"] = ("Chỉ tra dầu chỗ có chuyển động quay; ở đây kim chạy ngược nên chọn quay ngược.", "Tra tâm hai bánh răng và ổ trục xanh trên vòng quay, bỏ qua tấm vỏ và bu lông; gạt cần sang QUAY NGƯỢC rồi bấm THỬ."),
            ["R06"] = ("Năng lượng 70–90 và ổn định từ 80 trở lên.", "Chỉ mẫu B hoặc mẫu E đạt; rồi rà qua ba điểm cam trên đá."),
            ["R07"] = ("Lắp theo thứ tự ngược lại lúc tháo.", "Đặt lõi vào vỏ, rồi khóa chốt III, II, I."),
            ["R08"] = ("P từ 75, nhiệt 46–52, ổn định từ 85. Quá nóng thì tăng K. Nhiệt đã đạt mà ổn định còn thấp thì hạ K.", "Thử P 80 và K 80 (bấm − / + dưới mỗi núm)."),
        };

        public static RepairCatalog Ensure()
        {
            System.IO.Directory.CreateDirectory("Assets/_Project/Data/Repair");
            var c = AssetDatabase.LoadAssetAtPath<RepairCatalog>(Path);
            if (c == null) { c = ScriptableObject.CreateInstance<RepairCatalog>(); AssetDatabase.CreateAsset(c, Path); }
            var l = new List<RepairTaskEntry>
            {
                T("R01","M01",2,375,"Đặt tấm kết cấu","Đặt tấm theo khuôn, cố định; sai lệch vị trí ≤5 cm (tấm gia công kỹ ≤10 cm).",P("R02"),new[]{I("CRA01")},"BOOK01"),
                T("R02","M01",2,375,"Hàn tấm nứt","Ghép mảnh cũ, hàn dọc đường nứt; kiểm tra độ phủ.",null,new[]{I("CON01")},"BOOK01"),
                T("R03","M01",1,375,"Lắp bánh răng","Xoay bánh răng, lắp đúng trục; sai góc ≤5° (kỹ ≤10°).",null,new[]{I("CRA02")},"BOOK01"),
                T("R04","M01",1,375,"Bôi trơn vòng quay","Bôi trơn đúng điểm, chỉnh chiều quay, chạy thử.",P("R01","R02","R03","R20"),new[]{I("CON02")}),
                T("R05","M02",1,625,"Tháo lõi cũ","Mở chốt bảo vệ theo trình tự, tháo lõi cũ.",null,null),
                T("R06","M02",2,625,"Mài lõi mới","Quét, chọn đá theo ngưỡng, mài thành lõi mới; xác nhận chất lượng.",P("R04"),new[]{I("MAT04")},"BOOK03").Gives("CRA05"),
                T("R07","M02",2,625,"Lắp lõi năng lượng","Lắp tinh thể vào vỏ lõi, khóa chốt.",P("R05","R06"),new[]{I("CRA05")}),
                T("R08","M02",3,625,"Hiệu chỉnh lõi","Chọn công suất P và điều tiết K; dự đoán nhiệt/ổn định, chạy thử 5 giây, cân bằng ba điều kiện.",P("R07"),null,"BOOK03"),
                T("R09","M03",2,375,"Nhánh công suất cao","Khôi phục nhánh công suất cao: cắt, nối dây H, hàn và bọc đúng tuyến; sai lệch vị trí ≤5 điểm (kỹ ≤10).",null,new[]{I("CRA03",1,true,"H"),I("CON01")},"BOOK02"),
                T("R10","M03",1,375,"Đường điện cơ bản","Khôi phục đường điện cơ bản: tháo dây cháy, lắp dây N đúng hai cổng; sai lệch ≤5 điểm (kỹ ≤10).",null,new[]{I("CRA03",1,true,"N")},"BOOK01"),
                T("R11","M03",2,375,"Nối cổng theo ký hiệu","Nối cổng theo ký hiệu và quy tắc không giao đường; thử đường chính/phụ.",null,null,"BOOK02"),
                T("R12","M03",2,375,"Thay cầu chì","Kiểm tra cầu chì, chọn loại tương thích, lắp và thử mạch.",null,new[]{I("COM01")},"BOOK02"),
                T("R13","M04",1,250,"Xả và vệ sinh bình","Xả dung dịch cũ, lau và loại cặn trong bình.",null,new[]{I("TOOL06",1,false)}),
                T("R14","M04",1,250,"Đặt gioăng","Tháo khớp, đặt gioăng đúng chiều; sai lệch ≤5 điểm (kỹ ≤10).",null,new[]{I("CRA04")},"BOOK01"),
                T("R15","M04",1,250,"Lắp bơm tuần hoàn","Tháo bơm hỏng, lắp bơm tuần hoàn.",null,new[]{I("COM02")},"BOOK02"),
                T("R16","M04",3,250,"Nạp dung dịch làm mát","Nạp dung dịch, điều khiển hai van nạp/xả; mức và lưu lượng phản hồi trễ.",P("R13","R14","R15"),new[]{I("CON03",2)},"BOOK02"),
                T("R17","M05",1,375,"Thay hai công tắc","Tháo và thay hai công tắc hỏng.",null,new[]{I("COM03",2)}),
                T("R18","M05",1,375,"Thay chip","Mở khe, thay chip đúng loại và hướng.",null,new[]{I("COM04")},"BOOK02"),
                T("R19","M05",3,375,"Cấu hình công tắc","Gạt công tắc theo bộ quy tắc logic.",P("R17","R18"),null,"BOOK02"),
                T("R20","M05",3,375,"Hiệu chỉnh và ký hiệu","Xoay núm tới 50±5 (chip loại B: ±10), nhập chuỗi ký hiệu theo quy tắc: ○ sau △, □ sau ○. Tự suy ra thứ tự, thử 5 giây.",P("R19"),null,"BOOK02"),
                T("R21","M06",1,300,"Thay cảm biến","Thay cảm biến cộng hưởng.",null,new[]{I("COM05")},"BOOK03"),
                T("R22","M06",2,300,"Lắp thấu kính","Cắt, đánh bóng và lắp thấu kính.",null,new[]{I("CRA06")},"BOOK02","BOOK03"),
                T("R23","M06",3,600,"Căn chỉnh và lấy nét","Căn ngang/dọc, lấy nét; sai lệch lấy nét ≤5 điểm (kỹ ≤10).",P("R21","R22"),null,"BOOK03"),
                T("R24","M06",3,800,"Đồng bộ tọa độ","Kết nối đồng hồ, khớp tần số và pha với tín hiệu gốc.",P("R23"),new[]{I("TOOL01",1,false)},"BOOK03"),
            };
            // GDD v3.4 §5.1: ba mô-đun đã được sửa sẵn, máy bắt đầu ở T = 45 %.
            for (int i = 0; i < l.Count; i++)
            {
                var t = l[i];
                t.preInstalled = t.module == "M03" || t.module == "M04" || t.module == "M06";
                l[i] = t;
            }
            // Gợi ý ba bậc (GDD v3.4 §5.3): bậc 2 nêu quy tắc, bậc 3 chỉ đúng chỗ. Bậc 1 (trang sổ tay) tự sinh từ mã việc.
            for (int i = 0; i < l.Count; i++)
            {
                var t = l[i];
                if (Hints.TryGetValue(t.id, out var h)) { t.hintRule = h.rule; t.hintSpot = h.spot; }
                l[i] = t;
            }
            c.EditorSet(l.ToArray());
            AssetDatabase.SaveAssets();
            return c;
        }
    }
}
