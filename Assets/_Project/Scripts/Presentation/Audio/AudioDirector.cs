using System;
using System.Collections.Generic;
using SevenDays.Core;
using SevenDays.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SevenDays.Presentation.Audio
{
    /// <summary>
    /// Người nghe âm thanh (GDD §9.5): nhạc/ambient theo khu và pha, SFX theo sự kiện EventBus và trạng thái sẵn có.
    /// Chỉ đọc, không đổi gameplay; thiếu catalog/clip thì im lặng.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        const float RepeatGuard = 0.05f;

        AudioCatalog _cat;
        TimeManager _time; GameStateStack _state; WorldState _world; TutorialSettings _tut; MachineState _machine;
        IAreaService _areas; InteractionPromptState _prompt; PortalMenuState _portal;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        readonly Dictionary<AudioClip, float> _last = new Dictionary<AudioClip, float>();

        Loop _music, _ambience, _insects;
        AudioSource _sfx, _hold;
        bool _ready, _openingShown;
        float _promptSeen, _portalSeen, _stepTimer, _chimeTimer, _motifAt;
        AudioClip _motif;
        CharacterController _body;

        /// <summary>Hai nguồn đan chéo cho một lớp âm lặp.</summary>
        sealed class Loop
        {
            readonly AudioSource _a, _b; AudioSource _cur;
            public Loop(AudioSource a, AudioSource b) { _a = a; _b = b; _cur = a; }
            public AudioClip Clip => _cur.clip;

            public void Tick(AudioClip clip, float volume, float fadeSeconds)
            {
                if (clip != _cur.clip)
                {
                    _cur = _cur == _a ? _b : _a;
                    _cur.Stop(); _cur.clip = clip; _cur.volume = 0f;
                    if (clip != null) _cur.Play();
                }
                float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds);
                var old = _cur == _a ? _b : _a;
                _cur.volume = Mathf.MoveTowards(_cur.volume, clip != null ? volume : 0f, step);
                old.volume = Mathf.MoveTowards(old.volume, 0f, step);
                if (old.volume <= 0f && old.isPlaying) old.Stop();
            }
        }

        public void Init(AudioCatalog catalog) => _cat = catalog;
        /// <summary>Các clip SFX đã phát trong phiên (cho kiểm thử).</summary>
        public IReadOnlyCollection<AudioClip> PlayedClips => _last.Keys;

        AudioSource NewSource(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            return s;
        }

        void Start()
        {
            var sv = GameContext.Services;
            if (_cat == null || sv == null || !sv.TryGet(out EventBus bus)) { enabled = false; return; }
            sv.TryGet(out _time); sv.TryGet(out _state); sv.TryGet(out _world); sv.TryGet(out _tut); sv.TryGet(out _machine);
            sv.TryGet(out _prompt); sv.TryGet(out _portal);

            _music = new Loop(NewSource("MusicA", true), NewSource("MusicB", true));
            _ambience = new Loop(NewSource("AmbienceA", true), NewSource("AmbienceB", true));
            _insects = new Loop(NewSource("InsectsA", true), NewSource("InsectsB", true));
            _sfx = NewSource("Sfx", false);
            _hold = NewSource("RepairHold", true);

            _subs.Add(bus.Subscribe<PickupCollected>(_ => Play(SoundCue.Pickup)));
            _subs.Add(bus.Subscribe<ScanPerformed>(_ => Play(SoundCue.Scan)));
            _subs.Add(bus.Subscribe<BookRead>(_ => Play(SoundCue.Book)));
            _subs.Add(bus.Subscribe<RepairFeedback>(OnRepair));
            _subs.Add(bus.Subscribe<RepairTaskCompleted>(OnTaskDone));
            _subs.Add(bus.Subscribe<RepairWorkspaceClosed>(_ => _hold.Stop()));
            _subs.Add(bus.Subscribe<AreaTransitionStarted>(e => { if (e.Portal) Play(SoundCue.PortalDepart); }));
            _subs.Add(bus.Subscribe<AreaChanged>(e => { if (!e.Previous.IsEmpty) Play(SoundCue.PortalArrive); }));
            _subs.Add(bus.Subscribe<DayPhaseWarning>(e => Play(e.Upcoming == DayPhase.Night ? SoundCue.WarnDusk : SoundCue.WarnDawn)));
            _subs.Add(bus.Subscribe<DayPhaseChanged>(e => { if (e.Current == DayPhase.DayEnd) Play(SoundCue.DayEnd); }));
            _subs.Add(bus.Subscribe<TimeExpired>(_ => Play(SoundCue.TimeUp)));
            _subs.Add(bus.Subscribe<GameStateChanged>(OnState));
            Menu.MenuInput.Pressed += OnPressed;
            _ready = true;
            if (_time != null) TickDayBell(_time.Phase);   // khung hình đầu có thể dài hơn 3 s mở ngày
        }

        void OnPressed() => Play(SoundCue.UiConfirm);

        void OnDestroy() { Menu.MenuInput.Pressed -= OnPressed; foreach (var s in _subs) s.Dispose(); }

        static bool IsPanel(GameState s) => s == GameState.Reading || s == GameState.Dialogue;

        void OnState(GameStateChanged e)
        {
            if (IsPanel(e.Current) && !IsPanel(e.Previous)) Play(SoundCue.UiOpen);
            else if (IsPanel(e.Previous) && !IsPanel(e.Current)) Play(SoundCue.UiClose);
        }

        void OnRepair(RepairFeedback e)
        {
            switch (e.Action)
            {
                case RepairSoundAction.Grab:
                    if (_cat.TryGetPart(e.PartKind, out var p)) PlayClip(p.clip, p.volume, 0.05f);
                    else Play(SoundCue.RepairGrab);
                    break;
                case RepairSoundAction.Release: Play(SoundCue.RepairRelease); break;
                case RepairSoundAction.Step: Play(SoundCue.RepairStep); break;
                case RepairSoundAction.Error: Play(SoundCue.RepairError); break;
                case RepairSoundAction.HoldStart:
                    if (!_cat.TryGetHold(e.TaskId, out var h)) break;
                    _hold.clip = h.clip; _hold.volume = h.volume * _cat.sfxVolume * _cat.masterVolume; _hold.Play();
                    break;
                case RepairSoundAction.HoldStop: _hold.Stop(); break;
            }
        }

        void OnTaskDone(RepairTaskCompleted e)
        {
            Play(SoundCue.RepairDone);
            var module = AudioRules.ModuleCompletedBy(_machine, e.TaskId);
            if (module == null) return;
            _motif = _cat.Motif(module);
            _motifAt = Time.unscaledTime + 1.2f;   // sau tiếng hoàn tất việc
        }

        public void Play(SoundCue cue)
        {
            if (_cat == null || !_cat.TryGetCue(cue, out var e)) return;
            PlayClip(e.clips[UnityEngine.Random.Range(0, e.clips.Length)], e.volume, e.pitchJitter);
        }

        void PlayClip(AudioClip clip, float volume, float jitter)
        {
            if (clip == null || _sfx == null) return;
            if (_last.TryGetValue(clip, out var t) && Time.unscaledTime - t < RepeatGuard) return;
            _last[clip] = Time.unscaledTime;
            _sfx.pitch = 1f + UnityEngine.Random.Range(-jitter, jitter);
            _sfx.PlayOneShot(clip, volume * _cat.sfxVolume * _cat.masterVolume);
        }

        void Update()
        {
            if (!_ready) return;
            if (_areas == null) GameContext.Services?.TryGet(out _areas);
            var state = _state != null ? _state.Current : GameState.Playing;
            var phase = _time != null ? _time.Phase : DayPhase.Day;
            bool night = AudioRules.IsNight(phase);

            TickLoops(state, night);
            TickDayBell(phase);
            TickUi(state);
            TickFootsteps(state);
            TickChimes(state, night);

            if (_motif != null && Time.unscaledTime >= _motifAt) { PlayClip(_motif, 1f, 0f); _motif = null; }
        }

        void TickLoops(GameState state, bool night)
        {
            AreaSound area = default;
            if (_areas != null && !_areas.Current.IsEmpty) _cat.TryGetArea(_areas.Current.Value, out area);
            else _cat.TryGetArea(AudioRules.MenuArea, out area);   // menu chính: chưa vào khu nào vẫn có nhạc căn cứ
            float m = _cat.masterVolume * _cat.musicVolume * area.musicVolume;
            if (night) m *= _cat.nightMusicScale;
            if (IsPanel(state)) m *= _cat.readingMusicScale;
            float a = _cat.masterVolume * _cat.ambienceVolume;
            _music.Tick(area.music, m, _cat.crossfadeSeconds);
            _ambience.Tick(night ? _cat.nightWind : area.ambience, a * (night ? _cat.nightWindVolume : area.ambienceVolume), _cat.crossfadeSeconds);
            _insects.Tick(night ? _cat.nightInsects : null, a * _cat.nightInsectsVolume, _cat.crossfadeSeconds);
        }

        // Chuông đúng lúc chữ "Ngày …" hiện (kể cả sau tutorial).
        void TickDayBell(DayPhase phase)
        {
            bool story = GameContext.Services != null && GameContext.Services.TryGet(out WatchTracker w) && w.TrapEnabled;
            bool held = _world != null && (TutorialRules.IsActive(_tut, _time, _world) || PrologueRules.IsActive(story, _time, _world));
            bool showing = phase == DayPhase.DayOpening && !held;
            if (showing && !_openingShown) Play(SoundCue.DayBell);
            _openingShown = showing;
        }

        void TickUi(GameState state)
        {
            if (_prompt != null && _prompt.FeedbackUntil > _promptSeen) { _promptSeen = _prompt.FeedbackUntil; Play(SoundCue.UiError); }
            if (_portal != null && _portal.FeedbackUntil > _portalSeen) { _portalSeen = _portal.FeedbackUntil; Play(SoundCue.UiError); }
            var kb = Keyboard.current;
            if (kb != null && IsPanel(state) &&
                (kb.digit1Key.wasPressedThisFrame || kb.digit2Key.wasPressedThisFrame || kb.digit3Key.wasPressedThisFrame ||
                 kb.digit4Key.wasPressedThisFrame || kb.digit5Key.wasPressedThisFrame))
                Play(SoundCue.UiConfirm);
        }

        void TickFootsteps(GameState state)
        {
            if (state != GameState.Playing) return;
            if (_body == null)
            {
                var player = FindFirstObjectByType<Player.PlayerController>();
                if (player == null) return;
                _body = player.GetComponentInParent<CharacterController>();
                if (_body == null) return;
            }
            var v = _body.velocity; v.y = 0f;
            if (!_body.isGrounded || v.sqrMagnitude < 1f) { _stepTimer = 0f; return; }
            _stepTimer -= Time.deltaTime;
            if (_stepTimer > 0f) return;
            _stepTimer = _cat.footstepInterval;
            Play(SoundCue.Footstep);
        }

        void TickChimes(GameState state, bool night)
        {
            if (!night || state != GameState.Playing) return;
            _chimeTimer -= Time.deltaTime;
            if (_chimeTimer > 0f) return;
            _chimeTimer = UnityEngine.Random.Range(_cat.chimeInterval.x, _cat.chimeInterval.y);
            Play(SoundCue.CrystalChime);
        }
    }
}
