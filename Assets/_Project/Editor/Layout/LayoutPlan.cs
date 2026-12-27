using System.Collections.Generic;
using UnityEngine;

namespace SevenDays.EditorTools.Layout
{
    /// <summary>
    /// Bản thiết kế bố cục môi trường của một khu (tách khỏi gameplay): mạng đường theo điểm đến thật, ô đặt nhà, mảng đất,
    /// cụm đá, vùng chừa trống và biển chỉ đường. Vị trí gameplay (cổng, NPC, điểm nhặt, công trình nhiệm vụ) không nằm ở đây
    /// và không bị dời. Toạ độ (x, z) theo mét, tâm bản đồ ở (0, 0).
    /// </summary>
    public sealed class LayoutPlan
    {
        public enum Tier { Main, Secondary, Trail }

        public sealed class PathSpec
        {
            public string name; public Tier tier; public float width; public Vector2[] points;
            public PathSpec(string name, Tier tier, float width, params Vector2[] points) { this.name = name; this.tier = tier; this.width = width; this.points = points; }
        }

        /// <summary>Ô đặt nhà: vị trí dự kiến, khoảng lùi so với mép đường, bộ trang trí sân.</summary>
        public sealed class HouseSlot
        {
            public string model; public Vector2 at; public float setback; public int kit; public float yawBias;
            public HouseSlot(string model, float x, float z, float setback, int kit, float yawBias = 0f) { this.model = model; at = new Vector2(x, z); this.setback = setback; this.kit = kit; this.yawBias = yawBias; }
        }

        /// <summary>Mảng đất trống hình hữu cơ (elip méo theo nhiễu) thay cho mảng chữ nhật.</summary>
        public sealed class DirtPatch
        {
            public Vector2 at, radii; public float angle;
            public DirtPatch(float x, float z, float rx, float rz, float angle = 0f) { at = new Vector2(x, z); radii = new Vector2(rx, rz); this.angle = angle; }
        }

        /// <summary>Cụm đá lớn–vừa–nhỏ; front là hướng chừa khoảng đứng (đá lớn dồn về phía sau).</summary>
        public sealed class RockSite
        {
            public Vector2 at; public float scale; public float frontDeg; public bool crystals; public bool gameplayYard;
            public RockSite(float x, float z, float scale, float frontDeg, bool crystals = false, bool gameplayYard = false)
            { at = new Vector2(x, z); this.scale = scale; this.frontDeg = frontDeg; this.crystals = crystals; this.gameplayYard = gameplayYard; }
        }

        public sealed class SignSpec
        {
            public string texture; public Vector2 at; public Vector2 lookFrom;
            public SignSpec(string texture, float x, float z, float fromX, float fromZ) { this.texture = texture; at = new Vector2(x, z); lookFrom = new Vector2(fromX, fromZ); }
        }

        /// <summary>Cụm cây: tâm, bán kính, số cây. Khi có cụm thì không rải cây theo nhiễu nữa (tránh vòng cây quanh rìa).</summary>
        public sealed class TreeCluster
        {
            public Vector2 at; public float radius; public int count;
            public TreeCluster(float x, float z, float radius, int count) { at = new Vector2(x, z); this.radius = radius; this.count = count; }
        }

        /// <summary>Cột chỉ đường một trụ nhiều bảng mũi tên; mỗi bảng chỉ thẳng về đích của nó.</summary>
        public sealed class Signpost
        {
            public Vector2 at; public readonly List<(string key, Vector2 target)> boards = new List<(string, Vector2)>();
            public Signpost(float x, float z) { at = new Vector2(x, z); }
        }

        /// <summary>Đạo cụ dùng lại model sẵn có (đống vật liệu, đá…): toạ độ, hướng mặt trước, tỉ lệ.</summary>
        public sealed class PropSpec
        {
            public string model; public Vector2 at; public float yaw, scale;
            public PropSpec(string model, float x, float z, float yaw, float scale) { this.model = model; at = new Vector2(x, z); this.yaw = yaw; this.scale = scale; }
        }

        public string area; public int seed; public float radius;
        public readonly List<TreeCluster> treeClusters = new List<TreeCluster>();
        public Signpost signpost;
        public readonly List<PropSpec> props = new List<PropSpec>();
        public readonly List<PathSpec> paths = new List<PathSpec>();
        public readonly List<HouseSlot> houses = new List<HouseSlot>();
        public readonly List<(string name, Vector2 target)> faceToPath = new List<(string, Vector2)>();   // công trình cố định: chỉ xoay mặt tiền về điểm đích
        public readonly List<DirtPatch> dirt = new List<DirtPatch>();
        public readonly List<RockSite> rocks = new List<RockSite>();
        public readonly List<Vector3> clear = new List<Vector3>();             // (x, z, r): không cây, không đá
        public readonly List<Vector4> corridors = new List<Vector4>();         // (x1, z1, x2, z2): giữ tầm nhìn tới landmark
        public readonly List<Vector3> openMeadows = new List<Vector3>();       // (x, z, r): đồng cỏ thoáng, cây rất thưa
        public readonly List<Vector2> accentTrees = new List<Vector2>();       // cây đứng riêng làm điểm nhấn
        public readonly List<SignSpec> signs = new List<SignSpec>();
        public int treeBudget;

        static Vector2 V(float x, float z) => new Vector2(x, z);

        public static LayoutPlan For(string area) => area == "A01" ? A01() : area == "BASE" ? Base() : null;

        // ================= A01 — làng =================
        // Trục chính: cổng (nam) → quảng trường tháp đồng hồ → đồng cỏ → bãi đá năng lượng (bắc).
        // Nhánh tây tới thư viện, nhánh đông tới xưởng Felix rồi rẽ Y xuống bãi phế liệu; vòng Felix → kho → ngõ nhà phía đông
        // quay về trục chính. Ba cụm nhà (tây 4, tây nam 2, đông 3) và một nhà lẻ cạnh bãi phế liệu.
        static LayoutPlan A01()
        {
            var p = new LayoutPlan { area = "A01", seed = 7301, radius = 35.5f, treeBudget = 72 };

            p.paths.Add(new PathSpec("Cổng → quảng trường", Tier.Main, 2.3f, V(0f, -31.8f), V(0.7f, -27.4f), V(-0.5f, -23.4f), V(0.1f, -19.4f)));
            p.paths.Add(new PathSpec("Quảng trường → bãi đá", Tier.Main, 2.0f, V(0.3f, -4.6f), V(1.9f, 0.4f), V(1.1f, 5.6f), V(-0.9f, 10.6f), V(0.3f, 16.2f), V(0.6f, 20.8f), V(0.1f, 24.0f)));
            p.paths.Add(new PathSpec("Quảng trường → thư viện", Tier.Secondary, 1.6f, V(-7.3f, -13.4f), V(-10.6f, -15.0f), V(-14.2f, -15.7f), V(-17.6f, -14.9f), V(-20.0f, -14.1f)));
            p.paths.Add(new PathSpec("Quảng trường → xưởng Felix", Tier.Secondary, 1.6f, V(7.3f, -13.2f), V(10.6f, -15.1f), V(14.2f, -16.6f), V(18.2f, -17.3f), V(22.6f, -16.4f)));
            p.paths.Add(new PathSpec("Rẽ Y → bãi phế liệu", Tier.Trail, 1.3f, V(13.6f, -16.6f), V(14.9f, -18.9f), V(16.6f, -21.2f)));
            p.paths.Add(new PathSpec("Xưởng → kho (vòng)", Tier.Secondary, 1.4f, V(22.6f, -16.4f), V(24.9f, -12.6f), V(25.0f, -7.2f), V(26.3f, -2.3f)));
            p.paths.Add(new PathSpec("Ngõ đông → kho", Tier.Secondary, 1.4f, V(1.7f, 2.4f), V(6.8f, 1.9f), V(12.0f, -0.5f), V(17.1f, -1.9f), V(21.6f, -2.0f), V(26.3f, -2.3f)));
            p.paths.Add(new PathSpec("Ngõ tây", Tier.Secondary, 1.4f, V(-5.4f, -6.7f), V(-8.6f, -3.1f), V(-13.1f, -0.6f), V(-18.6f, 0.7f), V(-23.0f, 3.4f)));
            p.paths.Add(new PathSpec("Mòn tới bụi quả tây", Tier.Trail, 1.0f, V(-13.4f, -0.4f), V(-12.8f, 4.4f), V(-11.6f, 9.4f), V(-10.8f, 12.2f)));
            p.paths.Add(new PathSpec("Mòn tới bụi quả đông", Tier.Trail, 1.0f, V(0.6f, 13.2f), V(4.6f, 13.9f), V(8.2f, 13.8f)));
            p.paths.Add(new PathSpec("Ngõ tây nam", Tier.Trail, 1.2f, V(-0.3f, -24.6f), V(-4.6f, -23.3f), V(-9.1f, -21.7f), V(-14.0f, -21.1f)));

            p.houses.Add(new HouseSlot("SM_HOUSE_01_Red", -9.0f, 1.9f, 1.4f, 0));
            p.houses.Add(new HouseSlot("SM_HOUSE_05_Attic", -16.6f, -3.6f, 2.2f, 1, 6f));
            p.houses.Add(new HouseSlot("SM_HOUSE_02_Blue", -19.4f, 5.0f, 1.0f, 2, -8f));
            p.houses.Add(new HouseSlot("SM_HOUSE_01_Red", -25.8f, 6.2f, 1.8f, 3));
            p.houses.Add(new HouseSlot("SM_HOUSE_02_Blue", -8.6f, -25.8f, 1.6f, 4, 9f));
            p.houses.Add(new HouseSlot("SM_HOUSE_05_Attic", -15.8f, -24.9f, 1.1f, 5));
            p.houses.Add(new HouseSlot("SM_HOUSE_05_Attic", 6.6f, 6.0f, 2.0f, 6, -5f));
            p.houses.Add(new HouseSlot("SM_HOUSE_02_Blue", 11.4f, -4.8f, 1.3f, 7, 11f));
            p.houses.Add(new HouseSlot("SM_HOUSE_01_Red", 17.6f, 3.0f, 1.7f, 8, -7f));
            p.houses.Add(new HouseSlot("SM_HOUSE_01_Red", 7.2f, -25.0f, 2.4f, 9));
            p.faceToPath.Add(("SM_A01_05_Felix", V(17.5f, -17.2f)));   // mặt tiền về sân trước và đường từ quảng trường

            p.dirt.Add(new DirtPatch(17.6f, -24.3f, 6.0f, 4.2f, 12f));    // bãi phế liệu
            p.dirt.Add(new DirtPatch(0.2f, 27.0f, 6.4f, 3.0f, -6f));      // khoảng đứng trước bãi đá
            p.dirt.Add(new DirtPatch(18.8f, -15.6f, 4.4f, 1.9f, 4f));     // sân trước xưởng
            p.dirt.Add(new DirtPatch(-20.0f, -13.3f, 2.8f, 1.4f));        // bậc thư viện
            p.dirt.Add(new DirtPatch(26.6f, -1.6f, 2.5f, 1.5f, -10f));    // trước cửa kho
            p.dirt.Add(new DirtPatch(0.0f, -32.0f, 3.2f, 2.2f));          // chỗ đặt chân khi tới

            p.rocks.Add(new RockSite(0.0f, 31.6f, 1.5f, 180f, crystals: true, gameplayYard: true));
            p.rocks.Add(new RockSite(-21.5f, 23.5f, 1.15f, 135f, crystals: true));
            p.rocks.Add(new RockSite(22.8f, 19.2f, 0.95f, 225f));
            p.rocks.Add(new RockSite(-4.3f, 7.6f, 0.5f, 90f));
            p.rocks.Add(new RockSite(-27.6f, -12.8f, 1.05f, 80f));
            p.rocks.Add(new RockSite(25.2f, -27.6f, 0.7f, 300f));
            p.rocks.Add(new RockSite(9.8f, -31.4f, 0.55f, 0f));
            p.rocks.Add(new RockSite(27.4f, 12.6f, 0.75f, 250f));
            p.rocks.Add(new RockSite(-12.6f, 27.0f, 0.65f, 190f));

            p.clear.Add(new Vector3(0f, -12f, 9.6f));        // quảng trường
            p.clear.Add(new Vector3(0f, -32f, 4.5f));        // cổng
            p.corridors.Add(new Vector4(0f, -31f, 0f, -12f)); // nhìn thấy tháp đồng hồ ngay khi tới
            p.corridors.Add(new Vector4(0f, -4f, 0f, 30f));  // nhìn thấy bãi đá từ quảng trường
            p.openMeadows.Add(new Vector3(-6f, 16.5f, 9f));
            p.openMeadows.Add(new Vector3(7.5f, 17.5f, 8f));
            p.openMeadows.Add(new Vector3(-32.5f, -3.5f, 6.5f));   // khoảng hở ở rìa tây: rừng không thành vòng liền
            p.openMeadows.Add(new Vector3(-23.5f, -29.5f, 5f));
            p.accentTrees.Add(V(-27.5f, 13.8f));
            p.accentTrees.Add(V(13.4f, 10.4f));
            p.accentTrees.Add(V(-6.2f, -17.4f));
            p.accentTrees.Add(V(28.6f, -18.5f));

            p.signs.Add(new SignSpec("Sign_Workshop", 8.4f, -12.9f, 4f, -11f));
            p.signs.Add(new SignSpec("Sign_Scrap", 12.4f, -17.9f, 9f, -15f));
            p.signs.Add(new SignSpec("Sign_Library", -8.2f, -13.0f, -4f, -11f));
            p.signs.Add(new SignSpec("Sign_Store", 3.3f, 3.6f, 1f, -2f));
            p.signs.Add(new SignSpec("Sign_Gate", 1.9f, -20.6f, 0f, -16f));
            return p;
        }

        // ================= BASE — căn cứ =================
        // Xưởng sửa chữa giữa rừng (xem BaseHub): cổng ở 6 giờ quay mặt vào trong, cỗ máy ở trên giữa, sân đất hữu cơ ở giữa,
        // bàn gia công 9–10 giờ, kho 2–3 giờ. Một đường chính cổng → sân → cầu thang máy, hai nhánh nhỏ tới bàn gia công và
        // cửa kho. Cây theo cụm, một cột chỉ đường lệch bên đường ở lối vào sân.
        static LayoutPlan Base()
        {
            var p = new LayoutPlan { area = "BASE", seed = 4101, radius = 12.2f, treeBudget = 26 };
            var craft = BaseHub.Craft; var store = BaseHub.Store; var craftFront = BaseHub.CraftFront; var storeDoor = BaseHub.StoreDoor;

            p.paths.Add(new PathSpec("Cổng → sân → cỗ máy", Tier.Main, 2.0f, V(0f, -8.3f), V(0.45f, -6.5f), V(-0.25f, -4.6f), V(0.15f, -2.6f), V(-0.1f, -0.7f), V(0f, 0.7f)));
            p.paths.Add(new PathSpec("Sân → bàn gia công", Tier.Trail, 1.2f, V(-1.3f, -1.9f), V(-2.9f, -1.5f), V(-4.1f, -0.7f), craftFront));
            p.paths.Add(new PathSpec("Sân → cửa kho", Tier.Trail, 1.25f, V(1.3f, -2.1f), V(2.9f, -1.6f), V(4.0f, -0.6f), storeDoor));

            p.dirt.Add(new DirtPatch(0.35f, -1.35f, 3.3f, 2.5f, 11f));    // sân đất chính, lệch nhẹ
            p.dirt.Add(new DirtPatch(-0.9f, -0.2f, 2.1f, 1.6f, -18f));    // phần sân lan về phía bàn nhật ký
            p.dirt.Add(new DirtPatch(0.2f, 4.2f, 4.0f, 3.7f, 8f));        // nền đất quanh chân đế cỗ máy
            p.dirt.Add(new DirtPatch(craftFront.x - 0.2f, craftFront.y + 0.2f, 1.3f, 1.0f, -25f));   // chỗ đứng làm việc
            p.dirt.Add(new DirtPatch(storeDoor.x + 0.1f, storeDoor.y + 0.1f, 1.2f, 1.0f, 30f));      // trước cửa kho
            p.dirt.Add(new DirtPatch(0.1f, -9.0f, 2.2f, 1.5f, -4f));      // chân cổng

            p.rocks.Add(new RockSite(-9.8f, 6.9f, 0.75f, 140f, crystals: true));
            p.rocks.Add(new RockSite(10.4f, -2.4f, 0.5f, 220f));
            p.rocks.Add(new RockSite(-9.2f, -2.8f, 0.45f, 70f));
            p.rocks.Add(new RockSite(3.8f, -10.4f, 0.4f, 340f));

            p.clear.Add(new Vector3(0f, 4.2f, 4.3f));            // cỗ máy
            p.clear.Add(new Vector3(0.2f, -1.2f, 3.9f));         // sân trung tâm
            p.clear.Add(new Vector3(0f, -9.2f, 2.8f));           // cổng
            p.clear.Add(new Vector3(craft.x, craft.y, 2.2f));
            p.clear.Add(new Vector3(store.x, store.y, 3.0f));
            p.clear.Add(new Vector3(BaseHub.Nolan.x, BaseHub.Nolan.y, 1.4f));
            p.clear.Add(new Vector3(BaseHub.Desk.x, BaseHub.Desk.y, 1.6f));
            p.corridors.Add(new Vector4(0f, -8.5f, 0f, 4.5f));      // từ cổng thấy trọn cỗ máy
            p.corridors.Add(new Vector4(0f, -7.5f, craft.x, craft.y));
            p.corridors.Add(new Vector4(0f, -7.5f, store.x, store.y));

            // cây theo cụm, so le, không vòng quanh rìa
            p.accentTrees.Add(V(craft.x - 2.6f, craft.y + 2.4f));          // cây lớn lệch sau bàn gia công, tạo bóng mát
            p.treeClusters.Add(new TreeCluster(-5.4f, 9.4f, 2.4f, 3));     // sau-trái cỗ máy
            p.treeClusters.Add(new TreeCluster(5.6f, 8.6f, 2.0f, 2));      // sau-phải cỗ máy
            p.treeClusters.Add(new TreeCluster(0.6f, 11.6f, 1.2f, 1));     // xa phía sau
            p.treeClusters.Add(new TreeCluster(-9.4f, 2.0f, 1.6f, 2));     // cạnh bàn gia công
            p.treeClusters.Add(new TreeCluster(9.8f, 3.6f, 2.0f, 3));      // sau kho
            p.treeClusters.Add(new TreeCluster(-4.8f, -9.6f, 1.8f, 2));    // lối vào cổng, bên trái
            p.treeClusters.Add(new TreeCluster(5.6f, -7.8f, 1.2f, 1));     // lối vào cổng, bên phải (thưa hơn)
            p.treeClusters.Add(new TreeCluster(-8.8f, -6.2f, 1.4f, 1));    // cây lẻ giữa các khu
            p.treeClusters.Add(new TreeCluster(9.6f, -5.4f, 1.4f, 1));
            p.treeClusters.Add(new TreeCluster(-11.0f, 6.0f, 1.4f, 2));    // sâu phía rìa tây bắc
            p.treeClusters.Add(new TreeCluster(11.2f, 7.6f, 1.2f, 1));

            // đạo cụ có sẵn: sạp vật liệu cạnh bàn gia công và bên hông kho, đá nhỏ quanh khu làm việc
            p.props.Add(new PropSpec("SM_A01_07_Scrap", craft.x - 1.3f, craft.y - 2.0f, 40f, 0.5f));
            p.props.Add(new PropSpec("SM_A01_07_Scrap", store.x + 1.0f, store.y - 2.7f, -35f, 0.45f));
            p.props.Add(new PropSpec("PF_RockCluster", craft.x - 1.6f, craft.y + 1.4f, 20f, 0.7f));
            p.props.Add(new PropSpec("PF_Rock", store.x + 2.2f, store.y + 0.4f, 70f, 0.8f));

            p.signpost = new Signpost(2.5f, -6.1f);                       // lệch phải đường chính, ở lối vào sân
            p.signpost.boards.Add(("Machine", V(0f, 4.2f)));
            p.signpost.boards.Add(("Craft", craft));
            p.signpost.boards.Add(("Store", store));
            p.signpost.boards.Add(("Gate", V(0f, -9.7f)));
            return p;
        }
    }
}
