using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public sealed class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }
    public bool IsFading => fade != null;

    [SerializeField] private BgmSettings settings;

    private AudioSource source;
    private float playbackVolume;
    private Coroutine fade;
    private bool changingScene;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        source = GetComponent<AudioSource>();
        playbackVolume = source.volume;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        changingScene = false;
        PlayNow(settings.GetSceneClip(scene.path));
    }

    internal void PlayCurrentSceneBgm()
    {
        if (!changingScene) PlayNow(settings.GetSceneClip(SceneManager.GetActiveScene().path));
    }

    public void PlayBattleBgm()
    {
        var clip = settings.BattleClip;
        if (changingScene || (source.clip == clip && source.isPlaying)) return;
        FadeTo(clip);
    }

    public void BeginSceneFade()
    {
        changingScene = true;
        FadeTo(null);
    }

    private void FadeTo(AudioClip clip)
    {
        CancelFade();
        float duration = settings.FadeDuration;
        if (source.isPlaying && duration > 0f)
            fade = StartCoroutine(FadeThenPlay(duration, clip));
        else
            SetClip(clip);
    }

    private IEnumerator FadeThenPlay(float duration, AudioClip nextClip)
    {
        float initialVolume = source.volume;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            source.volume = Mathf.Lerp(initialVolume, 0f, elapsed / duration);
            yield return null;
        }
        fade = null;
        SetClip(nextClip);
    }

    private void PlayNow(AudioClip clip)
    {
        CancelFade();
        if (clip != null && source.clip == clip && source.isPlaying)
        {
            source.volume = playbackVolume;
            return;
        }
        SetClip(clip);
    }

    private void SetClip(AudioClip clip)
    {
        source.Stop();
        source.clip = clip;
        source.volume = playbackVolume;
        if (clip != null) source.Play();
    }

    private void CancelFade()
    {
        if (fade == null) return;
        StopCoroutine(fade);
        fade = null;
    }
}
