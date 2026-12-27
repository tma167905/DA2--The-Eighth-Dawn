using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Input;
using UnityEngine;

namespace SevenDays.Presentation
{
    /// <summary>
    /// Composition root đặt trong Persistent scene (ARCHITECTURE §4). Tạo EventBus, GameStateStack,
    /// InteractionPromptState, đăng ký IGameInput và đồng bộ InputContext theo trạng thái.
    /// Điểm truy cập dịch vụ duy nhất: GameContext.Services.
    /// Script Execution Order sớm (-100) để Awake chạy trước các hệ thống khác.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameRoot : MonoBehaviour
    {
        [SerializeField] InputSystemGameInput input;
        [SerializeField] GameState startState = GameState.Playing;
        [SerializeField] ItemCatalog itemCatalog;
        [SerializeField] PickupGroupCatalog pickupCatalog;
        [SerializeField] DayEventCatalog dayEventCatalog;
        [SerializeField] RepairCatalog repairCatalog;
        [SerializeField] AudioCatalog audioCatalog;   // GDD §9.5; null → không có âm thanh
        [SerializeField] Material skyMaterial;   // Skybox/Procedural (ART-S5); null → màu nền đơn sắc
        [SerializeField] StoryCatalog storyCatalog;   // GDD v3.4 §9; null → đồng hồ luôn ở trên tay, không có kết thúc
        public RepairCatalog RepairCatalog => repairCatalog;
        [Tooltip("Bật tutorial R05 trước Ngày 1 (bật khi S6.6 có R05 thật; tắt thì vào thẳng Ngày 1).")]
        [SerializeField] bool tutorialEnabled;
        [SerializeField, Tooltip("0 = seed ngẫu nhiên mỗi lượt chơi mới; khác 0 = cố định để test.")] int debugSeed = 0;

        EventBus _bus;
        Inventory _inventory;
        InventoryPickupBinder _pickupBinder;
        QuestBinder _questBinder;
        GateBinder _gateBinder;
        StoryBinder _storyBinder;
        GiftBinder _giftBinder;
        GameStateStack _state;
        WorldState _world;
        ServiceRegistry _registry;

        void Awake()
        {
            if (GameContext.Services != null)
            {
                Debug.LogError("[GameRoot] Đã có GameRoot khác trong phiên. Hủy bản trùng.", this);
                Destroy(this);
                return;
            }

            // Để máy chạy hết tốc độ (~400 hình/giây) thì nhịp hình không đều; khóa theo màn hình.
#if UNITY_EDITOR
            Application.targetFrameRate = 120;
#else
            QualitySettings.vSyncCount = 1;
#endif

            _bus = new EventBus();
            _state = new GameStateStack(GameState.Boot);
            _state.Changed += OnStateChanged;

            _registry = new ServiceRegistry();
            _registry.Register(_bus);
            _registry.Register(_state);
            _registry.Register(new InteractionPromptState());
            _world = new WorldState();
            _world.Changed += (f, v) => _bus.Publish(new FlagChanged(f, v));
            _registry.Register(_world);
            var time = new TimeManager();
            _registry.Register(time);
            _registry.Register(new PortalMenuState());
            _registry.Register(new NpcBusyState());
            var items = new DefinitionRegistry<ItemDefinition>();
            if (itemCatalog != null)
                foreach (var err in items.Load(itemCatalog.Items)) Debug.LogError("[GameRoot] ItemCatalog: " + err, this);
            _registry.Register(items);
            var machine = new MachineState(_world, repairCatalog != null ? repairCatalog.Tasks : null);
            machine.TaskCompleted += id => _bus.Publish(new RepairTaskCompleted(id));
            _registry.Register(machine);
            _registry.Register(new RepairUiState());
            _inventory = new Inventory();
            _inventory.Changed += (id, d) => _bus.Publish(new InventoryChanged(id, d));
            _pickupBinder = new InventoryPickupBinder(_bus, _inventory);
            _giftBinder = new GiftBinder(_bus, _world, _inventory);
            _registry.Register(_inventory);
            _registry.Register(new CraftMenuState());
            _registry.Register(new BagWatchState());
            _registry.Register(new KnowledgeState(_world));
            _registry.Register(new BookReadState());
            _registry.Register(new DialogueState());
            _questBinder = new QuestBinder(_bus, _world);
            _gateBinder = new GateBinder(_bus, _world);
            _registry.Register(new ScanLog());
            var watch = new WatchTracker(_world, storyCatalog != null);
            _registry.Register(watch);
            _registry.Register(new CoolingTimer());
            _registry.Register(new DocumentState());
            _registry.Register(new WorldLabelState());
            _registry.Register(new StoryScreenState());
            _registry.Register(new MainMenuState());
            _registry.Register(new PauseMenuState());
            if (storyCatalog != null) _registry.Register(storyCatalog);
            _storyBinder = new StoryBinder(_bus, _world, watch, time);
            if (pickupCatalog != null) _registry.Register(pickupCatalog);
            if (dayEventCatalog != null) _registry.Register(dayEventCatalog);
            _registry.Register(new TutorialSettings { Enabled = tutorialEnabled });
            _registry.Register(new ToastState());
            _registry.Register(debugSeed != 0 ? new PlacementSeed(debugSeed) : PlacementSeed.NewRandom());
            _registry.Register(new RestPromptState());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (GetComponent<DevCheats>() == null) gameObject.AddComponent<DevCheats>();
#endif
            if (GetComponent<SevenDays.Presentation.TimeSystem.TimeDriver>() == null) gameObject.AddComponent<SevenDays.Presentation.TimeSystem.TimeDriver>();
            var dayNight = GetComponent<SevenDays.Presentation.TimeSystem.DayNightLighting>();
            if (dayNight == null) dayNight = gameObject.AddComponent<SevenDays.Presentation.TimeSystem.DayNightLighting>();
            dayNight.SetSkyMaterial(skyMaterial);
            if (input != null) _registry.Register<IGameInput>(input);
            else Debug.LogError("[GameRoot] Chưa gán InputSystemGameInput.", this);
            GameContext.Set(_registry);
            if (GetComponent<World.PlacementResolver>() == null) gameObject.AddComponent<World.PlacementResolver>();
            if (GetComponent<TimeSystem.DayEventManager>() == null) gameObject.AddComponent<TimeSystem.DayEventManager>();
            if (GetComponent<Menu.PauseMenu>() == null) gameObject.AddComponent<Menu.PauseMenu>();   // trước MainMenu: menu chính dùng chung trang cài đặt
            if (GetComponent<Menu.BagWatchController>() == null) gameObject.AddComponent<Menu.BagWatchController>();
            if (GetComponent<SaveSystem.SaveService>() == null) gameObject.AddComponent<SaveSystem.SaveService>();
            if (GetComponent<Story.MainMenu>() == null) gameObject.AddComponent<Story.MainMenu>();   // menu chính, Tri thức x/4 (GDD v3.4 §9.6)
            if (storyCatalog != null)
            {
                if (GetComponent<Story.StoryDirector>() == null) gameObject.AddComponent<Story.StoryDirector>();
                if (GetComponent<Story.GuidePath>() == null) gameObject.AddComponent<Story.GuidePath>();
                if (GetComponent<Story.StoryBarks>() == null) gameObject.AddComponent<Story.StoryBarks>();
            }
            if (audioCatalog != null)
            {
                var audio = GetComponent<Audio.AudioDirector>();
                if (audio == null) audio = gameObject.AddComponent<Audio.AudioDirector>();
                audio.Init(audioCatalog);
            }
        }

        void Start()
        {
            if (_state == null) return;
            _state.SetBase(startState);
            ApplyInputContext();
        }

        void OnDestroy()
        {
            if (_state != null) _state.Changed -= OnStateChanged;
            _storyBinder?.Dispose();
            _giftBinder?.Dispose();
            if (GameContext.Services == _registry && _registry != null) GameContext.Set(null);
        }

        void OnStateChanged(GameState prev, GameState now)
        {
            ApplyInputContext();
            _bus.Publish(new GameStateChanged(prev, now));
        }

        void ApplyInputContext()
        {
            if (input != null) input.Context = GameStateRules.InputContextFor(_state.Current);
        }
    }
}
