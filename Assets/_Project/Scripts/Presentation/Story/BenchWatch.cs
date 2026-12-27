using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Repair;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using L = SevenDays.Presentation.Repair.PanelLayout;

namespace SevenDays.Presentation.Story
{
    /// <summary>Đồng hồ và vệt dầu ở góc dưới phải bảng M01 khi làm R04 (GDD v3.4 §9.1). Chỉ là hình và lời; vị trí thật nằm ở <see cref="WatchTracker"/>.</summary>
    public sealed class BenchWatch
    {
        const string WatchKind = "watch", MarkKind = "oilmark";
        GameObject _watch, _mark;

        public void Build(RepairBay b, Transform root)
        {
            if (b.Watch == null || !b.Watch.TrapEnabled) return;
            var at = L.P(L.WatchSpot, -0.01f);
            _mark = Wires.Handle(b, root, "OilMark", at, MarkKind, 0, A.U(34f));
            A.Circle(_mark.transform, "Stain", Vector3.zero, 30f, A.Oil, 0f, 20);
            A.Circle(_mark.transform, "Stain2", new Vector3(A.U(20f), A.U(-12f), -0.002f), 14f, A.Oil, 0f, 16);
            A.Ring(_mark.transform, "Rim", new Vector3(0f, 0f, -0.004f), 22f, 26f, A.Board, 0f);   // vòng sạch chỗ đồng hồ từng nằm

            _watch = Wires.Handle(b, root, "Watch", at + new Vector3(0f, 0f, -0.01f), WatchKind, 0, A.U(34f));
            A.Rect(_watch.transform, "Strap", Vector3.zero, 22f, 82f, A.Wood, 6f, 2f);
            A.Circle(_watch.transform, "Case", new Vector3(0f, 0f, -0.004f), 25f, A.Gold);
            A.Circle(_watch.transform, "Face", new Vector3(0f, 0f, -0.008f), 19f, A.Paper, 0f);
            A.Segment(_watch.transform, "Hour", new Vector3(0f, 0f, -0.012f), new Vector3(A.U(-7f), A.U(9f), -0.012f), 3f, A.Ink);
            A.Segment(_watch.transform, "Minute", new Vector3(0f, 0f, -0.012f), new Vector3(A.U(11f), A.U(8f), -0.012f), 2f, A.Ink);
            A.Circle(_watch.transform, "OilDrop", new Vector3(A.U(14f), A.U(-12f), -0.014f), 7f, A.Oil, 0f, 16);
            Refresh(b);
        }

        /// <summary>Tra tới điểm dầu thứ ba: máy rung, dầu đổ lên đồng hồ.</summary>
        public void TrySpill(RepairBay b, int oiledPoints)
        {
            if (_watch == null || oiledPoints < LubeRules.CorrectCount || !b.Watch.Spill()) return;
            Refresh(b);
            b.Fail(b.StoryLine(StoryIds.OilSpill));
        }

        /// <summary>Cập nhật hình và xử lý cú bấm. true nếu cú bấm đã được dùng.</summary>
        public bool Tick(RepairBay b)
        {
            if (_watch == null) return false;
            Refresh(b);
            if (b.Input == null || !b.Input.PrimaryPressed || !(b.Pick() is RepairPart p)) return false;
            if (p.kind == WatchKind) { b.Say(b.StoryLine(StoryIds.OilWet)); return true; }
            if (p.kind != MarkKind) return false;
            b.Watch.NoticeMissing();
            b.Say(b.StoryLine(StoryIds.OilMark));
            return true;
        }

        void Refresh(RepairBay b)
        {
            bool onTable = b.Watch.Location == WatchLocation.OnTable;
            _watch.SetActive(onTable);
            _mark.SetActive(!onTable && b.Watch.Location == WatchLocation.NolanHas);
        }
    }
}
