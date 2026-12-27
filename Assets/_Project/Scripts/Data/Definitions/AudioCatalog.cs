using System;
using UnityEngine;

namespace SevenDays.Data
{
    /// <summary>Tín hiệu âm thanh (GDD §9.5). Chỉ thêm vào cuối để không lệch asset đã lưu.</summary>
    public enum SoundCue
    {
        UiOpen, UiClose, UiConfirm, UiError, Pickup, Scan, Book,
        RepairGrab, RepairRelease, RepairStep, RepairError, RepairDone,
        PortalDepart, PortalArrive, DayBell, DayEnd, WarnDusk, WarnDawn, TimeUp,
        Footstep, CrystalChime
    }

    [Serializable] public struct CueEntry { public SoundCue cue; public AudioClip[] clips; [Range(0f, 1f)] public float volume; [Range(0f, 0.3f)] public float pitchJitter; }
    /// <summary>Âm khi cầm/bấm một loại linh kiện (RepairPart.kind); không có thì dùng RepairGrab.</summary>
    [Serializable] public struct PartSound { public string partKind; public AudioClip clip; [Range(0f, 1f)] public float volume; }
    /// <summary>Âm lặp khi giữ chuột rà (hàn, mài, lau…) theo mã việc.</summary>
    [Serializable] public struct HoldSound { public string taskId; public AudioClip clip; [Range(0f, 1f)] public float volume; }
    [Serializable] public struct ModuleMotif { public string moduleId; public AudioClip clip; }
    [Serializable] public struct AreaSound
    {
        public string areaId;
        public AudioClip music; [Range(0f, 1f)] public float musicVolume;
        public AudioClip ambience; [Range(0f, 1f)] public float ambienceVolume;
    }

    /// <summary>Bảng âm thanh data-driven: thay clip/âm lượng ở Inspector, không sửa code. Clip trống = im lặng.</summary>
    [CreateAssetMenu(menuName = "SevenDays/Audio Catalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float musicVolume = 0.45f;
        [Range(0f, 1f)] public float ambienceVolume = 0.5f;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Tooltip("Ban đêm giảm nhạc nền (GDD §9.5).")] [Range(0f, 1f)] public float nightMusicScale = 0.45f;
        [Tooltip("Hệ số nhạc khi đang đọc/thoại.")] [Range(0f, 1f)] public float readingMusicScale = 0.6f;
        public float crossfadeSeconds = 2.5f;
        public float footstepInterval = 0.36f;
        public Vector2 chimeInterval = new Vector2(7f, 18f);

        [Header("Ban đêm: côn trùng, gió")]
        public AudioClip nightInsects; [Range(0f, 1f)] public float nightInsectsVolume = 0.5f;
        public AudioClip nightWind; [Range(0f, 1f)] public float nightWindVolume = 0.35f;

        public CueEntry[] cues = Array.Empty<CueEntry>();
        public PartSound[] partSounds = Array.Empty<PartSound>();
        public HoldSound[] holdSounds = Array.Empty<HoldSound>();
        public ModuleMotif[] moduleMotifs = Array.Empty<ModuleMotif>();
        public AreaSound[] areas = Array.Empty<AreaSound>();

        public bool TryGetCue(SoundCue cue, out CueEntry entry)
        {
            foreach (var e in cues) if (e.cue == cue && e.clips != null && e.clips.Length > 0) { entry = e; return true; }
            entry = default; return false;
        }
        public bool TryGetArea(string id, out AreaSound area)
        {
            foreach (var a in areas) if (a.areaId == id) { area = a; return true; }
            area = default; return false;
        }
        public bool TryGetPart(string kind, out PartSound sound)
        {
            foreach (var p in partSounds) if (p.partKind == kind && p.clip != null) { sound = p; return true; }
            sound = default; return false;
        }
        public bool TryGetHold(string taskId, out HoldSound sound)
        {
            foreach (var h in holdSounds) if (h.taskId == taskId && h.clip != null) { sound = h; return true; }
            sound = default; return false;
        }
        public AudioClip Motif(string moduleId)
        {
            foreach (var m in moduleMotifs) if (m.moduleId == moduleId) return m.clip;
            return null;
        }
    }
}
