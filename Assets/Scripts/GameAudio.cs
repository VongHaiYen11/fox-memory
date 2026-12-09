using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum Sfx { Jump, Coin, Hurt, PowerUp, Explosion, Tap }

/// Background music per scene plus one-shot sound effects. Created automatically before the first scene loads
/// and kept across scene loads, so music keeps playing through respawns (a reload of the same scene).
/// Clips live in Resources/Audio/Music and Resources/Audio/Sfx. The main menu's Settings set
/// separate Music and Sound levels (0-1, saved), applied to the music track and the one-shot effects.
public sealed class GameAudio : MonoBehaviour
{
    private const float MusicVolume = 0.45f;
    private const float FadeTime = 0.6f;
    private const string MusicLevelKey = "FoxMemory.Audio.Music";
    private const string SoundLevelKey = "FoxMemory.Audio.Sound";

    /// Music level from Settings, 0-1. Changing it is heard at once; SaveLevels keeps it.
    public static float MusicLevel { get; set; } = 1f;
    /// Sound-effect level from Settings, 0-1.
    public static float SoundLevel { get; set; } = 1f;

    public static void LoadLevels()
    {
        MusicLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicLevelKey, 1f));
        SoundLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(SoundLevelKey, 1f));
    }

    public static void SaveLevels()
    {
        PlayerPrefs.SetFloat(MusicLevelKey, MusicLevel);
        PlayerPrefs.SetFloat(SoundLevelKey, SoundLevel);
        PlayerPrefs.Save();
    }

    private static readonly Dictionary<string, string> SceneMusic = new Dictionary<string, string>
    {
        { "OpeningCinematic", "somewhere only we know" },
        { "MainMenu", "happywalking" },
        { "Level1", "exploration" },
        { "Level2", "magic cliffs" },
        { "Level3", "summer nights" },
        { "Endless", "hurry_up_and_run" },
    };

    private static readonly Dictionary<Sfx, (string clip, float volume)> Effects = new Dictionary<Sfx, (string, float)>
    {
        { Sfx.Jump, ("jump", 0.5f) },
        { Sfx.Coin, ("coin", 0.6f) },
        { Sfx.Hurt, ("hurt", 0.8f) },
        { Sfx.PowerUp, ("power_up", 0.7f) },
        { Sfx.Explosion, ("explosion", 0.6f) },
        { Sfx.Tap, ("tap", 0.7f) },
    };

    private static GameAudio instance;
    private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private AudioSource music, effects;
    private AudioListener fallbackListener;
    private string currentTrack;
    private string pendingTrack;   // PlayTrack: starts once the current track has faded out
    private float pendingStartTime;
    private int appliedScene = -1;
    private float fadeTarget = MusicVolume;

    public static void Play(Sfx sfx)
    {
        if (instance != null && instance.clips.TryGetValue(sfx, out var clip) && clip != null)
            instance.effects.PlayOneShot(clip, Effects[sfx].volume * SoundLevel);
    }

    /// Switches the music to Resources/Audio/Music/<track>: the current track fades out first, then the new one
    /// fades in, from `startTime` seconds into the track. It plays until the next scene (or FadeOutMusic).
    public static void PlayTrack(string track, float startTime = 0f)
    {
        if (instance == null) return;
        if (Resources.Load<AudioClip>("Audio/Music/" + track) == null)
        {
            Debug.LogWarning($"[GameAudio] Missing music 'Assets/Resources/Audio/Music/{track}' (.ogg / .mp3 / .wav).");
            return;
        }
        if (instance.currentTrack == track && instance.music.isPlaying) return;
        instance.pendingTrack = track;
        instance.pendingStartTime = startTime;
        instance.fadeTarget = 0f;
    }

    /// Fades the music out (it stops once silent).
    public static void FadeOutMusic()
    {
        if (instance == null) return;
        instance.pendingTrack = null;
        instance.fadeTarget = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null)
            return;
        LoadLevels();
        var go = new GameObject("Game Audio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAudio>();
    }

    private void Awake()
    {
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        music.ignoreListenerPause = true;
        effects = gameObject.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        effects.ignoreListenerPause = true;
        foreach (var effect in Effects)
            clips[effect.Key] = Resources.Load<AudioClip>("Audio/Sfx/" + effect.Value.clip);

        fallbackListener = gameObject.AddComponent<AudioListener>();
        fallbackListener.enabled = false;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    /// Checked every frame instead of relying on SceneManager.sceneLoaded: pressing Play in an open scene
    /// loads it from Unity's play-mode backup, and that load can happen without sceneLoaded reaching us.
    private void ApplySceneIfChanged()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded || scene.handle == appliedScene)
            return;
        appliedScene = scene.handle;

        // Some scenes (Level 1) have no AudioListener on their camera; use ours there.
        // FindObjectsByType also returns disabled listeners (including ours), so count only other enabled ones.
        bool sceneHasListener = false;
        foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (listener != fallbackListener && listener.isActiveAndEnabled)
            {
                sceneHasListener = true;
                break;
            }
        }
        fallbackListener.enabled = !sceneHasListener;

        pendingTrack = null;
        if (SceneMusic.TryGetValue(scene.name, out var track))
            PlayMusic(track);
        else
            fadeTarget = 0f;
    }

    private void PlayMusic(string track, float startTime = 0f)
    {
        fadeTarget = MusicVolume;
        if (track == currentTrack && music.isPlaying)
            return;

        var clip = Resources.Load<AudioClip>("Audio/Music/" + track);
        if (clip == null)
            return;
        currentTrack = track;
        music.clip = clip;
        music.volume = 0f;
        music.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.1f));
        music.Play();
    }

    private void Update()
    {
        ApplySceneIfChanged();

        // Unscaled so the music still fades while a dialog has paused the game.
        music.volume = Mathf.MoveTowards(music.volume, fadeTarget * MusicLevel, Time.unscaledDeltaTime * MusicVolume / FadeTime);
        if (fadeTarget <= 0f && music.volume <= 0f && music.isPlaying)
        {
            music.Stop();
            currentTrack = null;
        }
        if (pendingTrack != null && !music.isPlaying)
        {
            string track = pendingTrack;
            pendingTrack = null;
            PlayMusic(track, pendingStartTime);
        }

        PlayTapOnUIPress();
    }

    /// One tap sound for every UI button, including the ones dialogs build at runtime.
    private void PlayTapOnUIPress()
    {
        Vector2 position;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            position = Mouse.current.position.ReadValue();
        else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            position = Touchscreen.current.primaryTouch.position.ReadValue();
        else
            return;

        var events = EventSystem.current;
        if (events == null)
            return;

        uiHits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = position }, uiHits);
        if (uiHits.Count == 0)
            return;

        var selectable = uiHits[0].gameObject.GetComponentInParent<Selectable>();
        if (selectable != null && selectable.IsInteractable())
            Play(Sfx.Tap);
    }
}
