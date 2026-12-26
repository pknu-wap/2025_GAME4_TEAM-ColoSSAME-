using UnityEngine;

public sealed class BgmSettings : ScriptableObject
{
    [SerializeField] private AudioClip mainMenuClip;
    [SerializeField] private AudioClip teamSelectClip;
    [SerializeField] private AudioClip bookClip;
    [SerializeField] private AudioClip strategySceneClip;
    [SerializeField] private AudioClip battleClip;
    [SerializeField, Min(0f)] private float fadeDuration = 0.4f;

    public AudioClip BattleClip => battleClip;
    public float FadeDuration => fadeDuration;

    public AudioClip GetSceneClip(string scenePath)
    {
        return scenePath switch
        {
            "Assets/Scenes/MainMenu.unity" => mainMenuClip,
            "Assets/Scenes/TeamSelect.unity" => teamSelectClip,
            "Assets/Scenes/Book.unity" or "Assets/Scenes/Book L2.unity" or
            "Assets/Scenes/Book_JW.unity" or "Assets/Scenes/Book_LKB.unity" or
            "Assets/Scenes/Book_lss.unity" or "Assets/Scenes/Scripts/Book.unity" => bookClip,
            "Assets/BattleK/Scenes/StrategyScene.unity" => strategySceneClip,
            _ => null
        };
    }
}
