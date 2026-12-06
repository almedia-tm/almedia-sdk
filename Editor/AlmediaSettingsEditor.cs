using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    public class AlmediaSettingsEditor : EditorWindow
    {
        private const string PrefPrefix = "com.almedialink.";

        private SerializedObject _serializedObject;
        private Vector2 _scrollPosition;

        // Styles - GUIStyle does not survive domain reload reliably, so we
        // rebuild every OnGUI. No persistent flag.
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _envValueStyle;

        // SDK Configuration
        private SerializedProperty _iosIntegrationKey;
        private SerializedProperty _androidIntegrationKey;
        private SerializedProperty _notificationPollIntervalSeconds;
        private SerializedProperty _enableDefaultNotificationUI;
        private SerializedProperty _autoInitializeFromPrefab;
        private SerializedProperty _disabledFeatures;

        // Game
        private SerializedProperty _gameName;
        private SerializedProperty _gameIcon;
        private SerializedProperty _currencyIcon;
        private SerializedProperty _currencyAmount;
        private SerializedProperty _currencyName;
        private SerializedProperty _offerCurrencyIcon;
        private SerializedProperty _offerCurrencyAmount;
        private SerializedProperty _offerCurrencyName;

        // Notifications
        private SerializedProperty _overlayTitle;
        private SerializedProperty _notificationBackgroundColor;

        // Default UI Prefabs
        private SerializedProperty _linkPopupPrefab;
        private SerializedProperty _offerPopupPrefab;
        private SerializedProperty _notificationCardPrefab;
        private SerializedProperty _activityOverlayPrefab;
        private SerializedProperty _linkBannerPrefab;

        internal const string LinkPopupHelp =
            "The popup ShowLink() presents. Assign a Prefab Variant, or a prefab with your own " +
            "AlmediaLinkPopupController, to customize it. A LinkButton opens the popup assigned on the " +
            "button itself. A popup assigned here ships in every build. Clear it if you never call ShowLink().";

        internal const string OfferPopupHelp =
            "The popup ShowOffer() presents before the offer screen. Assign a Prefab Variant, or a prefab with " +
            "your own AlmediaOfferPopupController, to customize it. Clear it when the game shows its own popup " +
            "before ShowOffer(). A popup assigned here ships in every build.";

        [MenuItem("Almedia/Settings")]
        public static void ShowWindow()
        {
            var window = GetWindow<AlmediaSettingsEditor>(true, "Almedia SDK");
            window.minSize = new Vector2(500, 450);
            window.Show();
        }

        private void OnEnable()
        {
            LoadSettings();
            EditorApplication.projectChanged += OnProjectChanged;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
        }

        private void OnFocus()
        {
            LoadSettings();
        }

        private void OnProjectChanged()
        {
            LoadSettings();
            Repaint();
        }

        private void InitStyles()
        {
            _titleStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                fixedHeight = 20
            };

            _headerStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                fixedHeight = 18
            };

            _envValueStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleRight
            };
        }

        private void LoadSettings()
        {
            var asset = GetOrCreateSettings();
            if (asset == null) return;

            _serializedObject = new SerializedObject(asset);

            _iosIntegrationKey = _serializedObject.FindProperty("_iosIntegrationKey");
            _androidIntegrationKey = _serializedObject.FindProperty("_androidIntegrationKey");
            _notificationPollIntervalSeconds = _serializedObject.FindProperty("_notificationPollIntervalSeconds");
            _enableDefaultNotificationUI = _serializedObject.FindProperty("_enableDefaultNotificationUI");
            _autoInitializeFromPrefab = _serializedObject.FindProperty("_autoInitializeFromPrefab");
            _disabledFeatures = _serializedObject.FindProperty("_disabledFeatures");

            _gameName = _serializedObject.FindProperty("_gameName");
            _gameIcon = _serializedObject.FindProperty("_gameIcon");
            _currencyIcon = _serializedObject.FindProperty("_currencyIcon");
            _currencyAmount = _serializedObject.FindProperty("_currencyAmount");
            _currencyName = _serializedObject.FindProperty("_currencyName");
            _offerCurrencyIcon = _serializedObject.FindProperty("_offerCurrencyIcon");
            _offerCurrencyAmount = _serializedObject.FindProperty("_offerCurrencyAmount");
            _offerCurrencyName = _serializedObject.FindProperty("_offerCurrencyName");

            _overlayTitle = _serializedObject.FindProperty("_overlayTitle");
            _notificationBackgroundColor = _serializedObject.FindProperty("_notificationBackgroundColor");

            _linkPopupPrefab = _serializedObject.FindProperty("_linkPopupPrefab");
            _offerPopupPrefab = _serializedObject.FindProperty("_offerPopupPrefab");
            _notificationCardPrefab = _serializedObject.FindProperty("_notificationCardPrefab");
            _activityOverlayPrefab = _serializedObject.FindProperty("_activityOverlayPrefab");
            _linkBannerPrefab = _serializedObject.FindProperty("_linkBannerPrefab");
        }

        private void OnGUI()
        {
            InitStyles();

            if (_serializedObject == null || _serializedObject.targetObject == null)
            {
                EditorGUILayout.HelpBox("Settings asset not found.", MessageType.Warning);
                if (GUILayout.Button("Create Settings Asset"))
                    LoadSettings();
                return;
            }

            _serializedObject.Update();

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            // Header
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Almedia SDK", _titleStyle);
            EditorGUILayout.LabelField($"v{Almedia.Version}", EditorStyles.miniLabel);
            GUILayout.Space(8);

            // Sections
            DrawStaticSection("SDK Configuration", DrawSDKConfiguration);
            GUILayout.Space(4);
            DrawCollapsibleSection("show_disabled_features", "Disabled Features", DrawDisabledFeatures);
            GUILayout.Space(4);
            DrawCollapsibleSection("show_game", "Game", DrawGame);
            GUILayout.Space(4);
            DrawCollapsibleSection("show_notifications", "Notifications", DrawNotifications, false);
            GUILayout.Space(4);
            DrawCollapsibleSection("show_prefab_overrides", "Default UI Prefabs", DrawDefaultUIPrefabs, false);
            GUILayout.Space(8);
            DrawEnvironment();

            EditorGUILayout.EndScrollView();

            if (GUI.changed)
            {
                _serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(_serializedObject.targetObject);
            }
        }

        #region Sections

        private void DrawSDKConfiguration()
        {
            var prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 220;

            DrawFieldWithWarning(_iosIntegrationKey, "iOS Integration Key", "iOS Integration Key is required.");
            DrawFieldWithWarning(_androidIntegrationKey, "Android Integration Key", "Android Integration Key is required.");
            DrawField(_notificationPollIntervalSeconds, "Polling Interval (sec)");
            DrawField(_enableDefaultNotificationUI, "Enable Default Notification UI");
            DrawField(_autoInitializeFromPrefab, "Auto-Initialize From Prefabs");

            EditorGUIUtility.labelWidth = prevLabelWidth;
        }

        private void DrawDisabledFeatures()
        {
            var prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 220;
            DrawFeatureToggles(_disabledFeatures);
            EditorGUIUtility.labelWidth = prevLabelWidth;
        }

        private void DrawGame()
        {
            DrawGameFields(_gameName, _gameIcon, _currencyIcon, _currencyAmount, _currencyName);
            DrawOfferCurrencyFields(_offerCurrencyIcon, _offerCurrencyAmount, _offerCurrencyName);
        }

        internal const string GameHelp =
            "The link popup and the offer popup show these. All are optional. An empty Game Name uses the " +
            "Product Name from Player Settings. An empty Game Icon hides the game's tile in the link popup.";

        internal const string OfferCurrencyHelp =
            "What the player gets in the game for an offer. The offer popup shows the currency step and " +
            "the button badge only while the icon, the amount and the name are all set. Otherwise it " +
            "shows the cash-out step.";

        internal const string CurrencyHelp =
            "What the player gets in the game for linking. The popup shows the currency row only " +
            "while the icon, the amount and the name are all set.";

        internal static void DrawGameFields(SerializedProperty gameName, SerializedProperty gameIcon,
            SerializedProperty currencyIcon, SerializedProperty currencyAmount, SerializedProperty currencyName)
        {
            EditorGUILayout.HelpBox(GameHelp, MessageType.Info);
            DrawField(gameName, "Game Name");
            DrawSprite(gameIcon, "Game Icon");
            GUILayout.Space(4);
            EditorGUILayout.LabelField("In-Game Currency", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(CurrencyHelp, MessageType.Info);
            DrawSprite(currencyIcon, "Currency Icon");
            currencyAmount.intValue = Mathf.Max(0, EditorGUILayout.IntField("Currency Amount", currencyAmount.intValue));
            DrawField(currencyName, "Currency Name");
        }

        internal static void DrawOfferCurrencyFields(SerializedProperty icon, SerializedProperty amount, SerializedProperty name)
        {
            GUILayout.Space(4);
            EditorGUILayout.LabelField("Offer Currency", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(OfferCurrencyHelp, MessageType.Info);
            DrawSprite(icon, "Offer Currency Icon");
            amount.intValue = Mathf.Max(0, EditorGUILayout.IntField("Offer Currency Amount", amount.intValue));
            DrawField(name, "Offer Currency Name");
        }

        private static void DrawSprite(SerializedProperty prop, string label)
        {
            prop.objectReferenceValue = EditorGUILayout.ObjectField(
                label, prop.objectReferenceValue, typeof(Sprite), false, GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private void DrawNotifications()
        {
            DrawField(_overlayTitle, "Activity Overlay Title");
            DrawField(_notificationBackgroundColor, "Background Color");
        }

        private void DrawDefaultUIPrefabs()
        {
            EditorGUILayout.HelpBox(LinkPopupHelp, MessageType.Info);
            DrawField(_linkPopupPrefab, "Link Popup");
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(OfferPopupHelp, MessageType.Info);
            DrawField(_offerPopupPrefab, "Offer Popup");
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(
                "The notification UI and the Link button banner the SDK spawns when 'Enable Default Notification UI' is on. " +
                "Assign Prefab Variants, or a prefab with your own AlmediaNotificationsController or AlmediaLinkBannerController, to " +
                "customize; variants automatically receive SDK updates for non-overridden properties. " +
                "Disabling the toggle clears these references so the prefabs (and their art) stay out " +
                "of your build; re-enabling restores the bundled defaults.",
                MessageType.Info);
            DrawField(_notificationCardPrefab, "Notification Card");
            DrawField(_activityOverlayPrefab, "Activity Overlay");
            DrawField(_linkBannerPrefab, "Link Banner");
        }

        private void DrawEnvironment()
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("Environment", _headerStyle);
                GUILayout.Space(2);
                DrawEnvRow("Unity Version", Application.unityVersion);
                DrawEnvRow("Platform", EditorUserBuildSettings.activeBuildTarget.ToString());
                DrawEnvRow("SDK Version", Almedia.Version);
            }
        }

        #endregion

        #region Helpers

        private void DrawStaticSection(string title, Action drawContent)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(title, _headerStyle);
                GUILayout.Space(4);
                drawContent();
            }
        }

        private void DrawCollapsibleSection(string key, string title, Action drawContent, bool defaultOpen = true)
        {
            string prefKey = PrefPrefix + key;
            bool expanded = EditorPrefs.GetBool(prefKey, defaultOpen);

            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.BeginHorizontal();
                bool newExpanded = EditorGUILayout.Foldout(expanded, "", true);
                EditorGUILayout.LabelField(title, _headerStyle);
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                if (newExpanded != expanded)
                    EditorPrefs.SetBool(prefKey, newExpanded);

                if (newExpanded)
                {
                    GUILayout.Space(4);
                    drawContent();
                }
            }
        }

        /// <summary>
        /// Draws a property field without rendering [Header] or other decorator attributes.
        /// Uses typed drawing methods instead of PropertyField to skip decorators.
        /// </summary>
        internal static void DrawField(SerializedProperty prop, string label)
        {
            var content = new GUIContent(label);
            switch (prop.propertyType)
            {
                case SerializedPropertyType.String:
                    prop.stringValue = EditorGUILayout.TextField(content, prop.stringValue);
                    break;
                case SerializedPropertyType.Integer:
                    prop.intValue = EditorGUILayout.IntField(content, prop.intValue);
                    break;
                case SerializedPropertyType.Boolean:
                    prop.boolValue = EditorGUILayout.Toggle(content, prop.boolValue);
                    break;
                case SerializedPropertyType.Float:
                    prop.floatValue = EditorGUILayout.FloatField(content, prop.floatValue);
                    break;
                case SerializedPropertyType.Color:
                    prop.colorValue = EditorGUILayout.ColorField(content, prop.colorValue);
                    break;
                default:
                    EditorGUILayout.PropertyField(prop, content);
                    break;
            }
        }

        /// <summary>
        /// One toggle per <see cref="AlmediaSDK.AlmediaFeature"/> the SDK knows, over the
        /// serialized list of wire names, so a new feature shows up without editor work.
        /// </summary>
        internal static void DrawFeatureToggles(SerializedProperty names)
        {
            EditorGUILayout.HelpBox(
                "Parts of the Link experience this game hides from every player. Permanent choices " +
                "go here; per-player rollouts and A/B tests are driven from code, which adds to this " +
                "set and never removes from it. The backend enforces the set.",
                MessageType.Info);

            foreach (var feature in AlmediaSDK.AlmediaFeature.All)
            {
                int index = IndexOf(names, feature.WireName);
                var content = new GUIContent(DisplayName(feature.WireName), FeatureTooltip(feature));
                bool disabled = EditorGUILayout.Toggle(content, index >= 0);

                if (disabled && index < 0)
                {
                    names.arraySize++;
                    names.GetArrayElementAtIndex(names.arraySize - 1).stringValue = feature.WireName;
                }
                else if (!disabled && index >= 0)
                {
                    names.DeleteArrayElementAtIndex(index);
                }
            }
        }

        private static int IndexOf(SerializedProperty names, string wireName)
        {
            for (int i = 0; i < names.arraySize; i++)
                if (names.GetArrayElementAtIndex(i).stringValue == wireName) return i;
            return -1;
        }

        // "reward_hub" -> "Reward Hub"
        private static string DisplayName(string wireName)
            => string.Join(" ", wireName.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

        private static string FeatureTooltip(AlmediaSDK.AlmediaFeature feature)
        {
            if (feature == AlmediaSDK.AlmediaFeature.Linking)
                return "Hide the linking entry point. A player who already linked keeps everything.";
            if (feature == AlmediaSDK.AlmediaFeature.RewardHub)
                return "Hide the reward hub screen. ShowRewardHub() becomes a no-op.";
            if (feature == AlmediaSDK.AlmediaFeature.Offer)
                return "Hide the offer screen. ShowOffer() becomes a no-op.";
            if (feature == AlmediaSDK.AlmediaFeature.Notifications)
                return "The player gets no Almedia notifications at all, in any UI. " +
                       "Enable Default Notification UI only decides whose UI renders them.";
            if (feature == AlmediaSDK.AlmediaFeature.Messages)
                return "The SDK never asks the backend for messages: no notifications, reward grants " +
                       "or progress updates. FetchNotifications() reports an error, and " +
                       "StartNotificationPolling() cannot turn it back on.";
            return null;
        }

        private static void DrawFieldWithWarning(SerializedProperty prop, string label, string warning)
        {
            DrawField(prop, label);
            if (string.IsNullOrWhiteSpace(prop.stringValue))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
        }

        private void DrawEnvRow(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label);
            EditorGUILayout.LabelField(value, _envValueStyle);
            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Settings Asset

        private static AlmediaSettings GetOrCreateSettings()
        {
            // Idempotent - copies from package defaults if the host-side asset is missing.
            AlmediaBootstrap.EnsureSettings();

            string path = AlmediaBootstrap.SettingsAssetPath();
            var asset = AssetDatabase.LoadAssetAtPath<AlmediaSettings>(path);
            if (asset != null) return asset;
            if (System.IO.File.Exists(path))
            {
                Debug.LogWarning($"[Almedia] {path} exists but does not load as settings; leaving it untouched.");
                return null;
            }

            // Last-resort fallback: package defaults missing too. Create an empty asset
            // so the editor window still renders. Should not happen in normal installs.
            asset = ScriptableObject.CreateInstance<AlmediaSettings>();

            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }

            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Debug.LogWarning($"[Almedia] Package defaults missing - created empty settings asset at {path}");
            return asset;
        }

        #endregion
    }
}
