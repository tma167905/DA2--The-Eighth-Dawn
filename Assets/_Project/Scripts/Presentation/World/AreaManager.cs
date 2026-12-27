using System.Collections;
using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.CameraSystem;
using SevenDays.Presentation.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.Presentation.World
{
    /// <summary>
    /// Nạp/gỡ scene khu vực additive trên Persistent scene, đặt người chơi vào SpawnPoint, mờ màn,
    /// chặn đồng hồ/điều khiển bằng GameState.Loading (lớp phủ). Đăng ký IAreaService qua GameContext.
    /// Persistent scene giữ: GameRoot, Player, Camera, AreaManager, ScreenFader.
    /// </summary>
    public sealed class AreaManager : MonoBehaviour, IAreaService
    {
        [SerializeField] AreaDefinition[] areas;
        [SerializeField] AreaDefinition startArea;
        [SerializeField] PlayerController player;
        [SerializeField] CameraDirector cameraDirector;
        [SerializeField] ScreenFader fader;

        EventBus _bus;
        GameStateStack _state;
        DefinitionRegistry<AreaDefinition> _registry;
        Scene _loaded;
        bool _hasLoaded;

        public AreaId Current { get; private set; }
        public AreaDefinition CurrentDefinition => _registry != null && _registry.TryGet(Current.Value, out var d) ? d : null;
        public System.Collections.Generic.IReadOnlyList<AreaDefinition> Areas => areas;
        public bool IsTransitioning { get; private set; }

        void Start()
        {
            var services = GameContext.Services;
            if (services == null) { Debug.LogError("[AreaManager] GameRoot chưa chạy.", this); return; }
            services.TryGet(out _bus);
            services.TryGet(out _state);
            services.Register<IAreaService>(this);

            _registry = new DefinitionRegistry<AreaDefinition>();
            foreach (var e in _registry.Load(areas)) Debug.LogError("[AreaManager] " + e, this);

            if (startArea != null) GoTo(startArea.AreaId, null);
        }

        void OnDestroy()
        {
            if (GameContext.Services != null) GameContext.Services.Unregister<IAreaService>();
        }

        public bool GoTo(AreaId area, string spawnId = null, float minSeconds = 0f)
        {
            if (IsTransitioning || _registry == null) return false;
            if (!_registry.TryGet(area.Value, out var def)) { Debug.LogError($"[AreaManager] Không có khu '{area.Value}'.", this); return false; }
            StartCoroutine(Transition(def, string.IsNullOrEmpty(spawnId) ? def.DefaultSpawnId : spawnId, minSeconds));
            return true;
        }

        IEnumerator Transition(AreaDefinition def, string spawnId, float minSeconds)
        {
            IsTransitioning = true;
            float startTime = Time.unscaledTime;
            var previous = Current;
            _state.Push(GameState.Loading);
            _bus?.Publish(new AreaTransitionStarted(minSeconds > 0f));
            if (fader != null) yield return fader.FadeTo(1f);

            if (_hasLoaded && _loaded.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_loaded);

            var op = SceneManager.LoadSceneAsync(def.SceneName, LoadSceneMode.Additive);
            if (op == null) { Debug.LogError($"[AreaManager] Không nạp được scene '{def.SceneName}' (có trong Build Settings chưa?).", this); Finish(false); yield break; }
            yield return op;

            _loaded = SceneManager.GetSceneByName(def.SceneName);
            _hasLoaded = true;
            SceneManager.SetActiveScene(_loaded);

            PlaceAtSpawn(spawnId);
            Current = def.AreaId;

            // Hiệu ứng cổng 3–5 s: kéo dài thay vì màn tải riêng (GDD §3.1). Màn đang đen nên chỉ cần chờ đủ thời gian.
            while (Time.unscaledTime - startTime < minSeconds) yield return null;

            if (fader != null) yield return fader.FadeTo(0f);
            Finish(true);
            _bus?.Publish(new AreaChanged(previous, Current));
        }

        void Finish(bool ok)
        {
            _state.Remove(GameState.Loading);
            IsTransitioning = false;
            if (!ok && fader != null) StartCoroutine(fader.FadeTo(0f));
        }

        void PlaceAtSpawn(string spawnId)
        {
            SpawnPoint found = null;
            foreach (var root in _loaded.GetRootGameObjects())
                foreach (var sp in root.GetComponentsInChildren<SpawnPoint>(true))
                    if (sp.SpawnId == spawnId) { found = sp; break; }
            if (found == null)
            {
                Debug.LogError($"[AreaManager] Không có SpawnPoint '{spawnId}' trong '{_loaded.name}'. Đặt người chơi tại gốc.", this);
                player.Teleport(Vector3.up * 0.1f, Quaternion.identity);
            }
            else player.Teleport(found.transform.position, found.transform.rotation);
            cameraDirector.SnapBehindPlayer(found != null ? found.transform.eulerAngles.y : 0f);
        }
    }
}
