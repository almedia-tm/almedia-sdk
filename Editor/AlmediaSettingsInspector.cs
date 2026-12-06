using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    [CustomEditor(typeof(AlmediaSettings))]
    public class AlmediaSettingsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var prevLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 220;

            EditorGUILayout.LabelField("SDK Configuration", EditorStyles.boldLabel);
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_iosIntegrationKey"), "iOS Integration Key");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_androidIntegrationKey"), "Android Integration Key");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_notificationPollIntervalSeconds"), "Polling Interval (sec)");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_enableDefaultNotificationUI"), "Enable Default Notification UI");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_autoInitializeFromPrefab"), "Auto-Initialize From Prefabs");

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Disabled Features", EditorStyles.boldLabel);
            AlmediaSettingsEditor.DrawFeatureToggles(serializedObject.FindProperty("_disabledFeatures"));

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Game", EditorStyles.boldLabel);
            AlmediaSettingsEditor.DrawGameFields(
                serializedObject.FindProperty("_gameName"),
                serializedObject.FindProperty("_gameIcon"),
                serializedObject.FindProperty("_currencyIcon"),
                serializedObject.FindProperty("_currencyAmount"),
                serializedObject.FindProperty("_currencyName"));
            AlmediaSettingsEditor.DrawOfferCurrencyFields(
                serializedObject.FindProperty("_offerCurrencyIcon"),
                serializedObject.FindProperty("_offerCurrencyAmount"),
                serializedObject.FindProperty("_offerCurrencyName"));

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Notifications", EditorStyles.boldLabel);
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_overlayTitle"), "Activity Overlay Title");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_notificationBackgroundColor"), "Background Color");

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Default UI Prefabs", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(AlmediaSettingsEditor.LinkPopupHelp, MessageType.Info);
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_linkPopupPrefab"), "Link Popup");
            GUILayout.Space(4);
            EditorGUILayout.HelpBox(AlmediaSettingsEditor.OfferPopupHelp, MessageType.Info);
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_offerPopupPrefab"), "Offer Popup");
            GUILayout.Space(4);
            EditorGUILayout.HelpBox(
                "The notification UI the SDK spawns when the default UI is enabled. Assign Prefab " +
                "Variants, or a prefab with your own AlmediaNotificationsController, to customize; " +
                "disabling the toggle clears these so the prefabs stay out of your build.",
                MessageType.Info);
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_notificationCardPrefab"), "Notification Card");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_activityOverlayPrefab"), "Activity Overlay");
            AlmediaSettingsEditor.DrawField(serializedObject.FindProperty("_linkBannerPrefab"), "Link Banner");

            EditorGUIUtility.labelWidth = prevLabelWidth;

            serializedObject.ApplyModifiedProperties();
        }
    }
}
