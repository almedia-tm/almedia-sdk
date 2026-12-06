using System.Collections.Generic;
using AlmediaSDK.UI;
using UnityEngine;
using UnityEngine.Serialization;

namespace AlmediaSDK
{
    [CreateAssetMenu(fileName = "AlmediaSettings", menuName = "Almedia/Settings", order = 0)]
    public sealed class AlmediaSettings : ScriptableObject
    {
        private const string ResourcePath = "AlmediaSettings";
        private const string LegacyResourcePath = "AlmediaLinkSettings";

        [Header("SDK Configuration")]
        [Tooltip("Almedia issued key identifying the host app on iOS")]
        [SerializeField] private string _iosIntegrationKey;

        [Tooltip("Almedia issued key identifying the host app on Android")]
        [SerializeField] private string _androidIntegrationKey;

        [Tooltip("Polling interval in seconds for fetching notifications")]
        [Min(5)]
        [SerializeField] private int _notificationPollIntervalSeconds = AlmediaConfig.DefaultPollInterval;

        [Tooltip("Decides whose UI renders notifications: on, the SDK's NotificationCard and ActivityOverlay; off, yours from OnNotificationsReceived. To stop notifications reaching the player at all, disable Notifications under Disabled Features.")]
        [SerializeField] private bool _enableDefaultNotificationUI = true;

        [Tooltip("When enabled, a LinkButton prefab initializes the SDK by itself (using the keys above) unless the host has already called Initialize. Disable when initialization timing must stay under host control, e.g. consent-gated flows.")]
        [SerializeField] private bool _autoInitializeFromPrefab = false;

        [Header("Disabled Features")]
        [Tooltip("Parts of the Link experience this game hides from every player. Permanent choices go here; per-player rollouts and A/B tests are driven from code, which can add to this set but never remove from it.")]
        [SerializeField] private List<string> _disabledFeatures = new List<string>();

        [Header("Game")]
        [Tooltip("The game's name as the link popup and the offer popup print it. Empty uses the Product Name from Player Settings.")]
        [SerializeField] private string _gameName;

        [Tooltip("The game's icon, shown in the link popup next to the Freecash icon. Empty hides it.")]
        [SerializeField] private Sprite _gameIcon;

        [Header("In-Game Currency")]
        [Tooltip("Icon of the in-game currency the player gets for linking. The link popup shows the currency row only while the icon, the amount and the name are all set.")]
        [SerializeField] private Sprite _currencyIcon;

        [Tooltip("How much of the in-game currency the player gets for linking.")]
        [Min(0)]
        [SerializeField] private int _currencyAmount;

        [Tooltip("The in-game currency's name as the link popup prints it after the amount, for example \"coins\".")]
        [SerializeField] private string _currencyName;

        [Header("Offer Currency")]
        [Tooltip("Icon of the in-game currency the player gets for an offer. The offer popup shows the currency step and the button badge only while the icon, the amount and the name are all set.")]
        [SerializeField] private Sprite _offerCurrencyIcon;

        [Tooltip("How much of the in-game currency the player gets for an offer.")]
        [Min(0)]
        [SerializeField] private int _offerCurrencyAmount;

        [Tooltip("The in-game currency's name as the offer popup prints it after the amount, for example \"gems\".")]
        [SerializeField] private string _offerCurrencyName;

        [Header("Notifications")]
        [Tooltip("Title shown at the top of the Activity Overlay (notification list modal).")]
        [SerializeField] private string _overlayTitle = "Notifications";

        [Tooltip("Notification card background color.")]
        [SerializeField] private Color _notificationBackgroundColor = new Color32(0x12, 0x12, 0x12, 0xFF);

        [Header("Default UI Prefabs (the notification UI the SDK spawns when enabled)")]
        [Tooltip("The notification card the SDK instantiates when notifications arrive. Assign a Prefab Variant, or a prefab with your own AlmediaNotificationsController, to customize it. Cleared automatically while the default notification UI is disabled so the prefab stays out of your build.")]
        [FormerlySerializedAs("_notificationCardOverride")]
        [SerializeField] private AlmediaNotificationsController _notificationCardPrefab;

        [Tooltip("The notification list overlay opened from a stacked card. Assign a Prefab Variant to customize it. Cleared automatically while the default notification UI is disabled.")]
        [FormerlySerializedAs("_activityOverlayOverride")]
        [SerializeField] private ActivityOverlayController _activityOverlayPrefab;

        [Tooltip("The banner the SDK shows for a Link button message that displays at the top of the screen. Assign a Prefab Variant, or a prefab with your own AlmediaLinkBannerController, to customize it. Cleared automatically while the default notification UI is disabled.")]
        [SerializeField] private AlmediaLinkBannerController _linkBannerPrefab;

        [Tooltip("The popup ShowLink() presents. Assign a Prefab Variant, or a prefab with your own AlmediaLinkPopupController, to customize it. A LinkButton opens the popup assigned on the button itself. A popup assigned here ships in every build. Clear it if you never call ShowLink().")]
        [SerializeField] private AlmediaLinkPopupController _linkPopupPrefab;

        [Tooltip("The popup ShowOffer() presents before the offer screen. Assign a Prefab Variant, or a prefab with your own AlmediaOfferPopupController, to customize it. Clear it when the game shows its own popup before ShowOffer(). A popup assigned here ships in every build.")]
        [SerializeField] private AlmediaOfferPopupController _offerPopupPrefab;

        // Undrawn. Settings assets from before 1.2.0 carry it, and it wins over the button's own
        // popup reference.
        [SerializeField] private AlmediaLinkPopupController _linkPopupOverride;

        // Bumped by AlmediaMigrations after each one-shot upgrade pass over host assets.
        [SerializeField, HideInInspector] internal int _migrationVersion;

        internal bool AutoInitializeFromPrefab => _autoInitializeFromPrefab;

        public string IosIntegrationKey => _iosIntegrationKey;
        public string AndroidIntegrationKey => _androidIntegrationKey;
        public int NotificationPollIntervalSeconds => _notificationPollIntervalSeconds;
        public bool EnableDefaultNotificationUI => _enableDefaultNotificationUI;

        public string OverlayTitle => _overlayTitle;
        public Color NotificationBackgroundColor => _notificationBackgroundColor;

        internal string GameName => string.IsNullOrWhiteSpace(_gameName) ? Application.productName : _gameName.Trim();
        internal Sprite GameIcon => _gameIcon;
        internal Sprite CurrencyIcon => _currencyIcon;
        internal int CurrencyAmount => _currencyAmount;
        internal string CurrencyName => _currencyName != null ? _currencyName.Trim() : string.Empty;
        internal bool HasCurrency => _currencyIcon != null && _currencyAmount > 0 && !string.IsNullOrWhiteSpace(_currencyName);

        internal Sprite OfferCurrencyIcon => _offerCurrencyIcon;
        internal int OfferCurrencyAmount => _offerCurrencyAmount;
        internal string OfferCurrencyName => _offerCurrencyName != null ? _offerCurrencyName.Trim() : string.Empty;
        internal bool HasOfferCurrency => _offerCurrencyIcon != null && _offerCurrencyAmount > 0 && !string.IsNullOrWhiteSpace(_offerCurrencyName);

        public AlmediaNotificationsController NotificationCardPrefab => _notificationCardPrefab;
        public ActivityOverlayController ActivityOverlayPrefab => _activityOverlayPrefab;

        internal AlmediaLinkPopupController LinkPopupPrefab => _linkPopupPrefab;
        internal AlmediaLinkPopupController LegacyLinkPopupOverride => _linkPopupOverride;
        internal AlmediaOfferPopupController OfferPopupPrefab => _offerPopupPrefab;
        internal AlmediaLinkBannerController LinkBannerPrefab => _linkBannerPrefab;

        private static AlmediaSettings _cachedInstance;
        private static bool _loadAttempted;

        /// <summary>
        /// Loads the settings asset from Resources/AlmediaSettings, falling back to Resources/AlmediaLinkSettings,
        /// its name before 1.3.0. Returns the cached instance on subsequent calls. Unity fake-null semantics
        /// auto-invalidate the cache if the underlying asset is destroyed; call
        /// <see cref="InvalidateCache"/> to force a fresh load in other cases
        /// (editor tooling, tests, domain-reload-disabled play mode). A failed load is remembered until <see cref="InvalidateCache"/> is called.
        /// </summary>
        public static AlmediaSettings Load()
        {
            if (_cachedInstance != null)
                return _cachedInstance;

            if (_loadAttempted && ReferenceEquals(_cachedInstance, null))
                return null;

            _cachedInstance = Resources.Load<AlmediaSettings>(ResourcePath)
                ?? Resources.Load<AlmediaSettings>(LegacyResourcePath);
            _loadAttempted = true;

            if (_cachedInstance == null)
            {
                AlmediaLog.Error(
                    $"[Almedia] Settings asset not found at Resources/{ResourcePath}. Open Almedia > Settings to create it.");
            }

            return _cachedInstance;
        }

        /// <summary>
        /// Clears the cached instance so the next <see cref="Load"/> call re-fetches
        /// from Resources. Useful for editor tooling and tests that swap the asset.
        /// </summary>
        public static void InvalidateCache()
        {
            _cachedInstance = null;
            _loadAttempted = false;
        }

        internal static AlmediaConfigDefaults ToDefaults(AlmediaSettings settings) => new AlmediaConfigDefaults
        {
            IosIntegrationKey = settings != null ? settings.IosIntegrationKey : null,
            AndroidIntegrationKey = settings != null ? settings.AndroidIntegrationKey : null,
            NotificationsPollingIntervalSec = settings != null ? settings.NotificationPollIntervalSeconds : (int?)null,
            DisabledFeatures = settings != null ? settings.DisabledFeatures() : null
        };

        // Stored as wire names so the asset stays readable and order-independent. A name this SDK
        // version does not know is skipped with a warning rather than failing initialization.
        private IEnumerable<AlmediaFeature> DisabledFeatures()
        {
            foreach (var name in _disabledFeatures)
            {
                if (AlmediaFeature.TryFromWireName(name, out var feature)) yield return feature;
                else AlmediaLog.Warning($"Ignoring unknown disabled feature '{name}' in the settings asset.");
            }
        }

#if UNITY_EDITOR
        private const string PkgCardPath = AlmediaPackage.Root + "/Runtime/Prefabs/NotificationCard.prefab";
        private const string PkgOverlayPath = AlmediaPackage.Root + "/Runtime/Prefabs/ActivityOverlay.prefab";
        private const string PkgBannerPath = AlmediaPackage.Root + "/Runtime/Prefabs/LinkBanner.prefab";

        private void OnValidate()
        {
            if (_notificationPollIntervalSeconds < 5)
                _notificationPollIntervalSeconds = AlmediaConfig.DefaultPollInterval;

            SyncNotificationPrefabsWithToggle();
            InvalidateCache();
        }

        // This asset ships via Resources, so a serialized prefab reference here force-includes that
        // prefab in every build regardless of the toggle - the references must track the toggle.
        private void SyncNotificationPrefabsWithToggle()
        {
            if (!_enableDefaultNotificationUI)
            {
                // Host-assigned prefabs survive the toggle. Bundled refs are cleared; so are refs
                // that read null (type mismatch) - their raw serialized reference still
                // force-includes the prefab in a build.
                if (_notificationCardPrefab == null || IsBundled(_notificationCardPrefab))
                    _notificationCardPrefab = null;
                if (_activityOverlayPrefab == null || IsBundled(_activityOverlayPrefab))
                    _activityOverlayPrefab = null;
                if (_linkBannerPrefab == null || IsBundled(_linkBannerPrefab))
                    _linkBannerPrefab = null;
                return;
            }

            // Re-enabling restores the bundled defaults; a host-assigned variant is left alone.
            if (_notificationCardPrefab == null)
                _notificationCardPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<NotificationCardController>(PkgCardPath);
            if (_activityOverlayPrefab == null)
                _activityOverlayPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<ActivityOverlayController>(PkgOverlayPath);
            if (_linkBannerPrefab == null)
                _linkBannerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<LinkBannerController>(PkgBannerPath);
        }

        private static bool IsBundled(Object asset)
        {
            if (asset == null) return false;
            return UnityEditor.AssetDatabase.GetAssetPath(asset).StartsWith(AlmediaPackage.Root);
        }
#endif
    }
}
