using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum TwoPlayerPhase { WaitingForIntro, Taunt, Handover, FoxyTurn, VillainTurn, Over }

/// Two-player Story Mode, on one keyboard, taking turns:
///   Foxy (Player 1) runs for TurnSeconds, then the purple villain (Player 2, "Shade") builds for TurnSeconds
///   while the world is frozen, and so on. A handover banner between turns waits for Space.
/// After Helper's chapter intro, Shade and Foxy talk in speech bubbles above their heads (HelperScript.Conversation,
/// a different one per chapter; each line about 10 s, or skip with Space / Enter / the ">"), then the first
/// handover starts.
/// Foxy wins by reaching the finish and winning the chapter challenge; the villain wins if Foxy dies.
/// Created automatically in story chapters when TwoPlayerSettings.Enabled is on.
public sealed class TwoPlayerMatch : MonoBehaviour
{
    public static TwoPlayerMatch Active { get; private set; }

    public TwoPlayerPhase Phase { get; private set; }
    /// The turn that starts after the current handover (or the turn being played).
    public bool VillainsTurn { get; private set; }
    public float TimeLeft { get; private set; }
    public bool? FoxyWon { get; private set; }
    public VillainController Villain { get; private set; }

    const float HandoverMinTime = 0.3f;   // ignore the key press that closed the previous dialog
    const float ResultDelay = 1.2f;       // let Foxy's death pose play before the result

    FoxyController foxy;
    CameraFollow2D cameraFollow;
    TwoPlayerHud hud;
    const float TauntSeconds = 10f;       // per line
    const float TauntMinSeconds = 0.4f;   // ignore the key that closed the intro / previous line
    HelperScript.Line[] conversation;
    int conversationLine;
    float tauntStartedAt;
    float handoverShownAt;

    static bool bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (scene, mode) => CreateForScene();
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (!TwoPlayerSettings.Enabled || Active != null) return;
        if (FindAnyObjectByType<StoryChapterFinish>() == null || FindAnyObjectByType<FoxyController>() == null) return;
        new GameObject("Two Player Match").AddComponent<TwoPlayerMatch>();
    }

    void Awake()
    {
        Active = this;
        foxy = FindAnyObjectByType<FoxyController>();
        foxy.reloadOnDeath = false;   // no revive dialog: dying ends the round
        foxy.autoRun = false;
        foxy.Died += OnFoxyDied;
        cameraFollow = Camera.main ? Camera.main.GetComponent<CameraFollow2D>() : null;

        Villain = VillainController.Create(foxy);
        hud = TwoPlayerHud.Create(this);
        Phase = TwoPlayerPhase.WaitingForIntro;
    }

    void OnDestroy()
    {
        if (foxy) foxy.Died -= OnFoxyDied;
        if (Active == this) Active = null;
    }

    void Update()
    {
        switch (Phase)
        {
            case TwoPlayerPhase.WaitingForIntro:
                // Helper's chapter intro (after the controls guide) comes first.
                if (HelperIntro.Done && Time.timeScale > 0f)
                    BeginTaunt();
                break;

            case TwoPlayerPhase.Taunt:
                if (Time.timeScale <= 0f) break;   // the controls guide was opened again
                float shown = Time.unscaledTime - tauntStartedAt;
                if (shown >= TauntSeconds || (shown >= TauntMinSeconds && (StartPressed() || NextLinePressed() || hud.TauntSkipped)))
                {
                    if (++conversationLine < conversation.Length)
                        ShowConversationLine();
                    else
                    {
                        hud.HideTaunt();
                        BeginHandover(villainNext: false);   // resets the handover's key delay, so this key won't start the turn
                    }
                }
                break;

            case TwoPlayerPhase.Handover:
                if (Time.timeScale > 0f && Time.unscaledTime - handoverShownAt >= HandoverMinTime && StartPressed())
                    BeginTurn();
                break;

            case TwoPlayerPhase.FoxyTurn:
            case TwoPlayerPhase.VillainTurn:
                // Scaled time: the clock stops while the pause menu, shop or challenge is open.
                TimeLeft -= Time.deltaTime;
                var kb = Keyboard.current;
                bool skip = Time.timeScale > 0f && kb != null && kb.tabKey.wasPressedThisFrame;
                if (TimeLeft <= 0f || skip) EndTurn();
                break;
        }
    }

    static bool StartPressed()
    {
        var kb = Keyboard.current;
        return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
    }

    /// Right arrow also moves the conversation on, like in Helper's story window (not on the handover screen,
    /// where Right is the next player's first move).
    static bool NextLinePressed() => Keyboard.current != null && Keyboard.current.rightArrowKey.wasPressedThisFrame;

    /// Shade and Foxy's opening conversation, in speech bubbles above their heads, with the world stopped.
    void BeginTaunt()
    {
        Phase = TwoPlayerPhase.Taunt;
        SetWorldFrozen(true);
        Villain.SetControlled(false);
        var finish = FindAnyObjectByType<StoryChapterFinish>();
        conversation = HelperScript.Conversation(finish != null ? finish.Chapter : 1);
        conversationLine = 0;
        ShowConversationLine();
    }

    void ShowConversationLine()
    {
        var line = conversation[conversationLine];
        var speaker = line.shade ? Villain.transform : foxy.transform;
        SetCameraTarget(speaker);
        tauntStartedAt = Time.unscaledTime;
        hud.ShowTaunt(line.text, speaker, line.shade);
    }

    void BeginHandover(bool villainNext)
    {
        Phase = TwoPlayerPhase.Handover;
        VillainsTurn = villainNext;
        TimeLeft = TwoPlayerSettings.TurnSeconds;
        handoverShownAt = Time.unscaledTime;
        SetWorldFrozen(true);
        Villain.SetControlled(false);
        SetCameraTarget(villainNext ? Villain.transform : foxy.transform);
        if (villainNext) Villain.PrepareTurn();   // fly in next to Foxy so the camera shows where they'll build
    }

    void BeginTurn()
    {
        TimeLeft = TwoPlayerSettings.TurnSeconds;
        GameAudio.Play(Sfx.Tap);
        if (VillainsTurn)
        {
            Phase = TwoPlayerPhase.VillainTurn;
            Villain.BeginTurn();
            Villain.SetControlled(true);
        }
        else
        {
            Phase = TwoPlayerPhase.FoxyTurn;
            SetWorldFrozen(false);
        }
    }

    void EndTurn()
    {
        if (Phase != TwoPlayerPhase.FoxyTurn && Phase != TwoPlayerPhase.VillainTurn) return;
        BeginHandover(villainNext: Phase == TwoPlayerPhase.FoxyTurn);
    }

    // ------------------------------------------------------------------ round end
    void OnFoxyDied()
    {
        if (Phase == TwoPlayerPhase.Over) return;
        Finish(foxyWon: false, ResultDelay);
    }

    /// Called by StoryChapterFinish when Foxy wins the chapter challenge.
    public void FoxyWins()
    {
        if (Phase == TwoPlayerPhase.Over) return;
        Finish(foxyWon: true, 0f);
    }

    void Finish(bool foxyWon, float delay)
    {
        Phase = TwoPlayerPhase.Over;
        FoxyWon = foxyWon;
        Villain.SetControlled(false);
        if (foxyWon) SetWorldFrozen(true);
        SetCameraTarget(foxy.transform);
        GameAudio.Play(foxyWon ? Sfx.PowerUp : Sfx.Explosion);
        Invoke(nameof(ShowResult), delay);
    }

    void ShowResult() => TwoPlayerResultPanel.Show(FoxyWon == true);

    // ------------------------------------------------------------------ helpers
    void SetCameraTarget(Transform t)
    {
        if (cameraFollow) cameraFollow.target = t;
    }

    /// Stops Foxy and every enemy in place without touching Time.timeScale (the game's dialogs use
    /// timeScale 0 to mean "a dialog is open").
    public void SetWorldFrozen(bool frozen)
    {
        if (foxy && !foxy.IsDead) foxy.SetFrozen(frozen);
        foreach (var enemy in FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            FreezeEnemy(enemy, frozen);
    }

    public static void FreezeEnemy(EnemyBase enemy, bool frozen)
    {
        if (enemy == null || enemy.IsDead) return;
        enemy.enabled = !frozen;
        var body = enemy.GetComponent<Rigidbody2D>();
        if (body) body.simulated = !frozen;
        var animator = enemy.GetComponent<Animator>();
        if (animator) animator.speed = frozen ? 0f : 1f;
    }

    /// True while the world is stopped (handover, villain's turn, result).
    public bool WorldFrozen => Phase != TwoPlayerPhase.FoxyTurn && Phase != TwoPlayerPhase.WaitingForIntro;
}
