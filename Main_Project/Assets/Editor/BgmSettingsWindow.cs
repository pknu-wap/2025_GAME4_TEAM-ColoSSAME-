using UnityEditor;
using UnityEngine;

public sealed class BgmSettingsWindow : EditorWindow
{
    private const string SettingsPath = "Assets/Scripts/Facilities/BGM/BgmSettings.asset";

    private SerializedObject settings;

    [MenuItem("Tools/Sound/BGM Settings")]
    private static void Open()
    {
        GetWindow<BgmSettingsWindow>("BGM Settings");
    }

    private void OnEnable()
    {
        var asset = AssetDatabase.LoadAssetAtPath<BgmSettings>(SettingsPath);
        if (asset != null) settings = new SerializedObject(asset);
    }

    private void OnGUI()
    {
        if (settings == null)
        {
            EditorGUILayout.HelpBox("BgmSettings.asset could not be loaded.", MessageType.Error);
            return;
        }

        settings.Update();
        EditorGUILayout.PropertyField(settings.FindProperty("mainMenuClip"), new GUIContent("MainMenu"));
        EditorGUILayout.PropertyField(settings.FindProperty("teamSelectClip"), new GUIContent("TeamSelect"));
        EditorGUILayout.PropertyField(settings.FindProperty("bookClip"), new GUIContent("Book"));
        EditorGUILayout.PropertyField(settings.FindProperty("strategySceneClip"), new GUIContent("StrategyScene"));
        EditorGUILayout.PropertyField(settings.FindProperty("battleClip"), new GUIContent("Battle"));
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(settings.FindProperty("fadeDuration"), new GUIContent("Fade Duration (s)"));
        if (settings.ApplyModifiedProperties())
        {
            AssetDatabase.SaveAssets();
            if (EditorApplication.isPlaying)
                SoundManager.Instance?.RefreshCurrentBgm();
        }
    }
}
