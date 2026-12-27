using System.Collections.Generic;
using System.IO;
using System.Linq;
using SevenDays.Data;
using SevenDays.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>
    /// Đặt import setting cho âm thanh bên ngoài (nguồn: Docs/ArtProduction/THIRD_PARTY_ASSETS.md), dựng AudioCatalog
    /// (GDD §9.5) và nối vào GameRoot của Persistent. Chạy lại sẽ ghi đè danh sách clip (hệ số âm lượng chung giữ nguyên).
    /// </summary>
    public static class AudioDataBuilder
    {
        const string Root = "Assets/Art/ThirdParty/";
        const string CatalogPath = "Assets/_Project/Data/Audio/AudioCatalog.asset";
        static readonly string[] Packs = { "Kenney_InterfaceSounds", "Kenney_RPGAudio", "Kenney_Jingles", "Rubberduck_SfxLoops", "OGA_Audio" };

        static Dictionary<string, AudioClip> _clips;

        [MenuItem("SevenDays/Build/Audio Data")]
        public static void Build()
        {
            _clips = new Dictionary<string, AudioClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", Packs.Select(p => Root + p).Append("Assets/_Project/Audio/Music").ToArray()))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                SetImport(path);
                _clips[Path.GetFileNameWithoutExtension(path)] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            var cat = AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<AudioCatalog>();
                AssetDatabase.CreateAsset(cat, CatalogPath);
            }

            cat.nightInsects = C("amb_night_crickets");
            cat.nightWind = C("amb_wind");

            cat.cues = new[]
            {
                Cue(SoundCue.UiOpen, 0.6f, 0f, "open_001"),
                Cue(SoundCue.UiClose, 0.6f, 0f, "close_001"),
                Cue(SoundCue.UiConfirm, 0.55f, 0f, "select_001"),
                Cue(SoundCue.UiError, 0.6f, 0f, "error_004"),
                Cue(SoundCue.Pickup, 0.9f, 0.06f, "handleSmallLeather", "handleSmallLeather2"),
                Cue(SoundCue.Scan, 0.7f, 0f, "question_001"),
                Cue(SoundCue.Book, 0.9f, 0f, "bookOpen"),
                Cue(SoundCue.RepairGrab, 0.55f, 0.08f, "click_001"),
                Cue(SoundCue.RepairRelease, 0.55f, 0.08f, "drop_002"),
                Cue(SoundCue.RepairStep, 0.75f, 0.03f, "confirmation_001"),
                Cue(SoundCue.RepairError, 0.6f, 0f, "error_004"),
                Cue(SoundCue.RepairDone, 0.8f, 0f, "jingles_STEEL00"),
                Cue(SoundCue.PortalDepart, 0.8f, 0f, "maximize_006"),
                Cue(SoundCue.PortalArrive, 0.7f, 0f, "glass_005"),
                Cue(SoundCue.DayBell, 0.9f, 0f, "bell_day"),
                Cue(SoundCue.DayEnd, 0.8f, 0f, "jingles_PIZZA07"),
                Cue(SoundCue.WarnDusk, 0.8f, 0f, "bong_001"),
                Cue(SoundCue.WarnDawn, 0.8f, 0f, "pluck_001"),
                Cue(SoundCue.TimeUp, 0.8f, 0f, "jingles_PIZZA16"),
                Cue(SoundCue.Footstep, 0.3f, 0.1f, "footstep00", "footstep01", "footstep02", "footstep03", "footstep04"),
                Cue(SoundCue.CrystalChime, 0.18f, 0.15f, "glass_001", "glass_002", "glass_003", "glass_004"),
            };

            cat.partSounds = new[]
            {
                Part("screw", "metalClick", 0.8f), Part("latch", "metalLatch", 0.8f),
                Part("bolt", "metalClick", 0.8f), Part("switch", "switch_002", 0.8f),
                Part("valve", "tick_001", 0.8f), Part("knob", "tick_001", 0.8f),
                Part("lock", "metalLatch", 0.8f), Part("cover", "metalLatch", 0.8f),
            };

            cat.holdSounds = new[]
            {
                Hold("R02", "noise_01", 0.3f),   // hàn
                Hold("R06", "saw", 0.25f),       // mài
                Hold("R09", "noise_02", 0.3f),   // hàn dây
                Hold("R13", "pump_01", 0.45f),   // xả / lau
                Hold("R22", "rolling", 0.35f),   // đánh bóng
            };

            cat.moduleMotifs = new[]
            {
                Motif("M01", "jingles_STEEL02"), Motif("M02", "jingles_STEEL04"), Motif("M03", "jingles_STEEL07"),
                Motif("M04", "jingles_STEEL10"), Motif("M05", "jingles_STEEL12"), Motif("M06", "jingles_STEEL15"),
            };

            cat.areas = new[]
            {
                Area("BASE", "music_base_calm", 0.8f, "amb_wind", 0.12f),
                Area("A01", "music_a01_calm", 0.9f, "amb_wind", 0.18f),
                Area("A02", "music_a02_factory", 0.75f, "machine_03", 0.2f),
                Area("A03", "music_a03_crystalcave", 0.9f, "ambient_01", 0.3f),
            };

            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(PersistentSceneBuilder.PersistentPath, OpenSceneMode.Single);
            var root = Object.FindFirstObjectByType<GameRoot>();
            if (root == null) { Debug.LogError("[AudioDataBuilder] Không thấy GameRoot trong Persistent."); return; }
            GreyboxKit.SetRef(root, "audioCatalog", AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AudioDataBuilder] {_clips.Count} clip, đã nối AudioCatalog vào GameRoot và lưu Persistent.");
        }

        // Nhạc/ambient dài: nén, phát dạng stream; SFX ngắn giữ mặc định.
        static void SetImport(string path)
        {
            var name = Path.GetFileName(path);
            if (!name.StartsWith("music_") && !name.StartsWith("amb_")) return;
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.Streaming) return;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }

        static AudioClip C(string name)
        {
            if (_clips.TryGetValue(name, out var c)) return c;
            Debug.LogError("[AudioDataBuilder] Thiếu clip: " + name);
            return null;
        }

        static CueEntry Cue(SoundCue cue, float volume, float jitter, params string[] names)
            => new CueEntry { cue = cue, volume = volume, pitchJitter = jitter, clips = names.Select(C).Where(c => c != null).ToArray() };
        static PartSound Part(string kind, string name, float volume) => new PartSound { partKind = kind, clip = C(name), volume = volume };
        static HoldSound Hold(string task, string name, float volume) => new HoldSound { taskId = task, clip = C(name), volume = volume };
        static ModuleMotif Motif(string module, string name) => new ModuleMotif { moduleId = module, clip = C(name) };
        static AreaSound Area(string id, string music, float musicVolume, string ambience, float ambienceVolume)
            => new AreaSound { areaId = id, music = C(music), musicVolume = musicVolume, ambience = C(ambience), ambienceVolume = ambienceVolume };
    }
}
