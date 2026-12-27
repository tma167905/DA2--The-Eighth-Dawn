using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Repair;
using UnityEngine;
using A = SevenDays.Presentation.Repair.PanelArt;
using L = SevenDays.Presentation.Repair.PanelLayout;

namespace SevenDays.Presentation.Story
{
    /// <summary>
    /// Khe định vị của R08 (GDD v3.4 §9.2), ô "khe đồng hồ" trên hình M02: cắm đồng hồ thì máy mới đọc được tọa độ.
    /// Sau lần chạy thử đầu, Nolan bảo Casper rời đi; rút đồng hồ ra lúc đó dẫn tới đối chất. Đèn khe luôn nói thật.
    /// </summary>
    public sealed class LocatorSlot
    {
        const string SlotKind = "slot";
        GameObject _slot, _watch, _lamp;
        TextMesh _label;

        /// <summary>Khe có tương tác ở lượt này không (bẫy đồng hồ đang mở).</summary>
        public static bool Enabled(RepairBay b) => b.Watch != null && b.Watch.TrapEnabled && !b.Watch.TrapDone;

        public void Build(RepairBay b, Transform root)
        {
            if (!Enabled(b)) return;
            var c = L.WatchSlot;
            _slot = Wires.Handle(b, root, "LocatorSlot", L.P(c, -0.01f), SlotKind, 0, A.U(60f));
            A.Rect(_slot.transform, "Gap", new Vector3(A.U(-62f), 0f, 0f), 70f, 14f, A.Ink, 7f, 0f);
            _watch = A.Circle(_slot.transform, "Watch", new Vector3(A.U(-62f), 0f, -0.006f), 17f, A.Gold);
            A.Circle(_watch.transform, "Face", new Vector3(0f, 0f, -0.004f), 12f, A.Paper, 0f);
            _lamp = A.Circle(_slot.transform, "Lamp", new Vector3(A.U(-104f), A.U(14f), -0.006f), 6f, A.Off, 2f, 16);
            _label = A.Text(_slot.transform, "", new Vector3(A.U(44f), 0f, -0.01f), 15f, A.Ink);
            Refresh(b);
        }

        /// <summary>Xử lý cú bấm vào khe. true nếu đã dùng cú bấm.</summary>
        public bool Tick(RepairBay b)
        {
            if (_slot == null || b.Input == null || !b.Input.PrimaryPressed || !(b.Pick() is RepairPart p) || p.kind != SlotKind) return false;
            if (b.Watch.Location == WatchLocation.InSlot)
            {
                b.Watch.ReturnToWrist();
                if (b.World.IsSet(StoryFlags.SlotBaited)) b.LeaveForConfrontation();
            }
            else if (b.Watch.InsertIntoSlot()) b.Say(b.StoryLine(StoryIds.SlotNumbers));
            else ReportEmpty(b);
            Refresh(b);
            return true;
        }

        /// <summary>Chạy thử được chưa; chưa thì báo lý do.</summary>
        public bool CheckReady(RepairBay b)
        {
            if (b.Watch == null || b.Watch.SlotReady)
            {
                float wait = b.CoolingLeft;
                if (wait <= 0f) return true;
                b.Fail(string.Format(b.StoryLine(StoryIds.SlotCooling), Mathf.CeilToInt(wait)));
                return false;
            }
            ReportEmpty(b);
            return false;
        }

        /// <summary>Sau mỗi lần chạy thử: hỏng thì làm nguội; lần đầu thì Nolan bảo rời đi.</summary>
        public void OnRunFinished(RepairBay b, bool passed)
        {
            if (b.Watch == null || !b.Watch.TrapEnabled) return;
            if (!passed) b.StartCooling();
            if (b.Watch.Location == WatchLocation.InSlot && b.World.Set(StoryFlags.SlotBaited)) b.Toast(StoryIds.SlotBait, 12f);
            Refresh(b);
        }

        void ReportEmpty(RepairBay b)
        {
            b.Watch.NoticeMissing();
            b.Fail(b.StoryLine(StoryIds.SlotEmpty));
        }

        void Refresh(RepairBay b)
        {
            if (_slot == null) return;
            bool inSlot = b.Watch.Location == WatchLocation.InSlot;
            _watch.SetActive(inSlot);
            A.Tint(_lamp, inSlot ? A.Ok : A.Off);
            _label.text = inSlot ? (b.World.IsSet(StoryFlags.SlotBaited) ? "có thể rút" : "đã cắm") : "khe đồng hồ";
        }
    }
}
