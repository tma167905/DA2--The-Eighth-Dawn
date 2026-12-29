# The Eighth Dawn – Bình minh thứ tám

Game giải đố góc nhìn thứ ba, đồ họa 3D low-poly. Đồ án II.

Casper tỉnh dậy cạnh một cỗ máy dịch chuyển hỏng và không nhớ gì. Người lạ tên Nolan giúp anh sửa máy để về nhà. Người chơi đi tìm vật tư, đọc tài liệu, sửa từng mô-đun bằng các câu đố thao tác tay, và dần nhận ra có những chỗ không khớp.

## Chạy dự án

1. Cài **Unity 6000.3.11f1** (URP) và **Git LFS**.
2. Chạy `git lfs install`, rồi clone repo này.
3. Mở thư mục bằng Unity Hub.
4. Chạy menu **SevenDays > Build > Maps (BASE, A01)** một lần nếu thư mục `Scenes` chưa có `Area_BASE` và `Area_A01`.
5. Mở scene `Assets/_Project/Scenes/Persistent.unity` và bấm Play.

Menu **SevenDays > Build > Maps (BASE, A01)** dựng lại toàn bộ dữ liệu và hai map. Muốn thay một khối bằng model: lưu prefab cùng tên vào `Assets/_Project/Prefabs/Map` (ví dụ `ThuVien.prefab`, gốc ở giữa đáy) rồi chạy lại menu.

**Lưu ý:** menu Maps xóa và dựng lại cả hai scene, kể cả phần cảnh làm tay (`Dawn Landscape`, đồ trang trí đặt tay). Khi map đã có cảnh, dùng **SevenDays > Build > Update A01 in place (GDD 3.4, keep art)**: menu này chỉ thay điểm nhặt, cửa kho và dữ liệu, giữ nguyên mọi thứ khác.

Lượt chơi dài 3 ngày, mỗi ngày 5 phút sáng và 2 phút tối. Người chơi sửa 12 việc ở M01, M02, M05; ba mô-đun còn lại đã được sửa sẵn. Game mở bằng menu chính: [1] chơi mới, [2] tiếp tục từ bản lưu, [3] xem thẻ "Tri thức x/4" (mỗi kết thúc mở một thẻ, giữ qua các lượt), [4] cài đặt, [5] thoát. Khi đang chơi, Esc mở bảng tạm dừng (lưu, cài đặt, về menu). Lượt mới mở đầu bằng cảnh tỉnh dậy và quyển nhật ký trên bàn sửa chữa; đọc xong mới hiện "Ngày đầu tiên" (trong Editor, F4 bỏ qua đoạn này).

## Điều khiển

| Phím | Tác dụng |
|---|---|
| W A S D, chuột | Di chuyển, nhìn |
| E | Tương tác, lật trang thoại |
| Tab | Túi đồ |
| Q | Đồng hồ: ngày, tín hiệu, bản đồ, kết quả quét |
| 1–9 | Chọn câu trả lời, việc sửa, đích của cổng |
| M, Enter | Trong khoang sửa: mở sổ tay, chạy thử |
| A / D hoặc ← / → | Lật trang nhật ký |
| Esc | Đóng, thoát |

## Cấu trúc code

Code nằm trong `Assets/_Project/Scripts`, chia assembly theo tầng. Tầng dưới không biết tầng trên.

| Assembly | Vai trò |
|---|---|
| `SevenDays.Data` | Dữ liệu thiết kế bất biến (ScriptableObject): vật phẩm, việc sửa, hội thoại, tài liệu, cốt truyện |
| `SevenDays.Save` | DTO và file lưu |
| `SevenDays.Core` | Luật chơi bằng C# thuần: thời gian, máy, câu đố, cờ thế giới, cốt truyện |
| `SevenDays.Presentation` | MonoBehaviour: nhân vật, camera, tương tác, khoang sửa, chuyển khu |
| `SevenDays.UI` | Chỉ đọc trạng thái và vẽ |
| `SevenDays.Editor` | Công cụ dựng dữ liệu và scene |

Ba ý chính:

- **Trạng thái gốc là cờ** trong `WorldState`. Phần còn lại (khóa hay mở, tiến độ máy, đồng hồ đang ở đâu) được tính lại từ cờ, nên lưu và nạp không bị lệch.
- **Các hệ thống nói chuyện qua `EventBus`** và nhận dịch vụ từ `ServiceRegistry`, do `GameRoot` tạo khi vào game.
- **Luật tách khỏi hình**: luật nằm ở Core và có test; MonoBehaviour chỉ lo nhập phím và hiển thị.

Phần cốt truyện: `WatchTracker` (đồng hồ ở đâu), `EndingRules` (điều kiện bốn kết thúc), `SignalRules` (số ngày và tín hiệu), `DocumentReader` (nhật ký) trong `Core/Story`; `StoryDirector` trong `Presentation/Story` điều phối.

## Kiểm thử

**Window > General > Test Runner**. EditMode kiểm tra luật chơi và dữ liệu, PlayMode kiểm tra tương tác và va chạm.

Trong Editor có phím thử nhanh, hiện ở cuối màn hình (F9 để ẩn). Bản phát hành không có các phím này.

## Đang làm

- Model nhà cửa, cổng và cỗ máy (hiện là khối trống để canh tỉ lệ).
- Giao diện chính thức thay cho giao diện tạm. Đoạn mở đầu hiện là các trang chữ trên nền tối, chưa có hiệu ứng mắt mở và camera lia quanh máy.
- Các mục "nên có" và "nếu còn giờ" của GDD v3.4 §10.2 đã có bản đầu: gợi ý ba bậc trong khoang sửa (sai thì nhắc trang sổ tay, 15 giây nêu quy tắc, 30 giây chỉ chỗ), lõi CRA05 mài kỹ (chuột phải ở R06, 90 giây), đêm cuối ở A01 (kim đồng hồ làng đứng im, bóng Casper đi trễ 0,3 giây).

## Nguồn asset

Các gói bên ngoài dưới đây dùng giấy phép CC0 1.0.

| Gói | Tác giả |
|---|---|
| [Interface Sounds](https://opengameart.org/content/interface-sounds) | Kenney |
| [50 RPG Sound Effects](https://opengameart.org/content/50-rpg-sound-effects) | Kenney |
| [85 Short Music Jingles](https://opengameart.org/content/85-short-music-jingles) | Kenney |
| [30 CC0 SFX Loops](https://opengameart.org/content/30-cc0-sfx-loops) | rubberduck |
| Nhạc và âm nền (nguồn từng file trong `Assets/Art/ThirdParty/OGA_Audio/LICENSE.txt`) | neonarkade, cynicmusic, tamesu, wolfgang, wipics, PWL |

## Công cụ AI

Dự án có dùng AI hỗ trợ: Claude (viết code và tài liệu), ChatGPT (ảnh tham khảo, hình 2D trong `Assets/_Project/Art/UI`), Meshy (mô hình 3D).

Font: Lora, Nunito, Patrick Hand (SIL Open Font License, kèm file giấy phép trong `Assets/_Project/Art/Fonts`).
