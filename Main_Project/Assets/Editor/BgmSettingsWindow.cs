using System.Collections.Generic;
using BattleK.Scripts.AI.Skill.Base;
using BattleK.Scripts.CharacterCreator;
using BattleK.Scripts.Data.ClassInfo;
using UnityEditor;
using UnityEngine;

public sealed class BgmSettingsWindow : EditorWindow
{
    private const string SettingsPath = "Assets/Scripts/Facilities/BGM/BgmSettings.asset";
    private const string ClassesPath = "Assets/BattleK/SO/UnitCreate/TestClassDefDB.asset";

    private SerializedObject settings;
    private ClassDefinitionDatabase classes;
    private readonly HashSet<UnitClass> expandedClasses = new();
    private Vector2 scrollPosition;

    [MenuItem("Tools/Sound/BGM Settings")]
    private static void Open()
    {
        GetWindow<BgmSettingsWindow>("BGM Settings");
    }

    private void OnEnable()
    {
        var asset = AssetDatabase.LoadAssetAtPath<BgmSettings>(SettingsPath);
        if (asset != null) settings = new SerializedObject(asset);
        classes = AssetDatabase.LoadAssetAtPath<ClassDefinitionDatabase>(ClassesPath);
    }

    private void OnGUI()
    {
        if (settings == null)
        {
            EditorGUILayout.HelpBox("BgmSettings.asset could not be loaded.", MessageType.Error);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(scrollPosition);
        scrollPosition = scroll.scrollPosition;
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

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("전투 효과음", EditorStyles.boldLabel);
        if (!classes)
        {
            EditorGUILayout.HelpBox("직업 데이터를 불러올 수 없습니다.", MessageType.Warning);
            return;
        }

        foreach (var entry in classes.definitions)
        {
            if (entry?.Definition == null) continue;
            var unitClass = entry.UnitClass;
            if (!EditorGUILayout.Foldout(expandedClasses.Contains(unitClass), ClassLabel(unitClass), true))
            {
                expandedClasses.Remove(unitClass);
                continue;
            }

            expandedClasses.Add(unitClass);
            using var indent = new EditorGUI.IndentLevelScope();
            var definition = entry.Definition;
            DrawCastSound("평타", definition.NormalAttackData);
            var pool = definition.CommonSkillPool;
            if (!pool || pool.skills == null) continue;
            foreach (var skill in pool.skills)
                DrawCastSound(skill?.skillName, skill?.asset?.editorAsset);
        }
    }

    private static string ClassLabel(UnitClass unitClass) => unitClass switch
    {
        UnitClass.Legionary => "군단병",
        UnitClass.Skirmisher => "척후병",
        UnitClass.Magician => "마법사",
        UnitClass.Assasin => "암살자",
        UnitClass.Priest => "사제",
        UnitClass.Gladiator => "검투사",
        _ => unitClass.ToString()
    };

    private static void DrawCastSound(string label, SkillSO skill)
    {
        if (!skill)
        {
            EditorGUILayout.HelpBox($"{label} 스킬 연결을 확인하세요.", MessageType.Warning);
            return;
        }

        using var data = new SerializedObject(skill);
        var clip = data.FindProperty(nameof(SkillSO.CastSound));
        EditorGUILayout.ObjectField(clip, typeof(AudioClip), new GUIContent(label, skill.Description));
        if (data.ApplyModifiedProperties())
            AssetDatabase.SaveAssetIfDirty(skill);
    }
}
