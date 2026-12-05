using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// "Collect these to finish the level" intro shown when a story level starts.
///
/// The required items are read from the scene itself: every Collectible with
/// CollectibleType.Memory counts as one required piece. Puzzle pieces and the known
/// memory items (rose, watering can, hourglass) show their own sprite; anything else
/// shows a question mark. The player presses Start to dismiss it and begin playing.
[DefaultExecutionOrder(-50)]
public sealed class LevelIntroDialog : MonoBehaviour
{
    const string SpriteFolder = "ShopUI/";
    const string WindowSprite = "window_cream";
    const string SlotSprite = "slot_cream_normal";
    const string ButtonNormalSprite = "button_cream_normal";
    const string ButtonHoverSprite = "button_cream_hover";
    const string ButtonPressedSprite = "button_cream_pressed";
    const string QuestionSprite = "icon_question";

    StoryDialogTheme theme;
    Color Ink => theme.Ink;
    Color PaperDim => theme.MutedInk;

    static bool bootstrapTried;
    static bool shownThisScene;

    Sprite LoadSprite(string name)
    {
        var sprite = theme.Load(name);
        if (sprite == null)
            Debug.LogWarning($"[LevelIntro] Missing 'Assets/Resources/{SpriteFolder}{name}.png'.");
        return sprite;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (bootstrapTried)
            return;
        bootstrapTried = true;

        SceneManager.sceneLoaded += (scene, mode) =>
        {
            shownThisScene = false;
            CreateForScene();
        };
        CreateForScene();
    }

    static void CreateForScene()
    {
        if (shownThisScene || FindAnyObjectByType<LevelIntroDialog>() != null)
            return;

        if (FindAnyObjectByType<FoxyController>() == null || FindAnyObjectByType<StoryChapterFinish>() == null)
            return;

        shownThisScene = true;
        new GameObject("Level Intro").AddComponent<LevelIntroDialog>().Build();
    }

    // ------------------------------------------------------------ build
    void Build()
    {
        theme = FindAnyObjectByType<StoryChapterFinish>()?.DialogTheme ?? default;
        var font = Resources.Load<Font>(SpriteFolder + "Monogram Bitmap");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        gameObject.AddComponent<GraphicRaycaster>();

        if (EventSystem.current == null)
        {
            var events = new GameObject("Intro Event System");
            events.transform.SetParent(transform, false);
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();
        }

        // Dim layer behind the window.
        var dim = NewRect("Dim", transform);
        Stretch((RectTransform)dim.transform);
        var dimImage = dim.AddComponent<Image>();
        dimImage.color = new Color(0.054f, 0.035f, 0.043f, 0.72f);
        dimImage.raycastTarget = true;

        var windowGo = NewRect("Window", transform);
        var window = (RectTransform)windowGo.transform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(1100f, 600f);

        var frame = windowGo.AddComponent<Image>();
        frame.sprite = LoadSprite(WindowSprite);
        frame.type = Image.Type.Sliced;

        var title = MakeText(window, "Title", "Collect to unlock challenge", 96, font, Ink, TextAnchor.MiddleCenter);
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -30f);
        titleRect.sizeDelta = new Vector2(-60f, 112f);
        title.gameObject.AddComponent<BitmapTextPixelScale>();

        var required = CollectRequired(SceneManager.GetActiveScene().name);
        BuildRows(window, font, required);

        var start = MakeTextButton(window, "Start", font);
        var startRect = (RectTransform)start.transform;
        startRect.anchorMin = startRect.anchorMax = new Vector2(0.5f, 0f);
        startRect.pivot = new Vector2(0.5f, 0f);
        startRect.anchoredPosition = new Vector2(0f, 34f);
        startRect.sizeDelta = new Vector2(260f, 84f);
        start.onClick.AddListener(Close);

        Time.timeScale = 0f;
        EventSystem.current?.SetSelectedGameObject(start.gameObject);
    }

    /// Everything the player must collect in this level.
    /// Level 2 asks for 4 puzzle pieces plus 3 hidden items (rose, watering can, hourglass),
    /// which are shown as question marks. Other levels list the memory items placed in the scene.
    static List<CollectibleKind> CollectRequired(string sceneName)
    {
        var found = new List<CollectibleKind>(8);

        if (sceneName == "Level2")
        {
            found.Add(CollectibleKind.Puzzle);
            found.Add(CollectibleKind.Puzzle);
            found.Add(CollectibleKind.Puzzle);
            found.Add(CollectibleKind.Puzzle);
            found.Add(CollectibleKind.Secret);
            found.Add(CollectibleKind.Secret);
            found.Add(CollectibleKind.Secret);
            return found;
        }

        foreach (var c in FindObjectsByType<Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (c.type != CollectibleType.Memory)
                continue;

            var sr = c.GetComponentInChildren<SpriteRenderer>();
            found.Add(LevelCollectibles.Identify(c.name, sr != null && sr.sprite != null ? sr.sprite.name : null));
        }

        foreach (var carrier in FindObjectsByType<ItemCarrier>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var item = carrier.itemPrefab;
            if (item == null || !item.TryGetComponent<Collectible>(out var collectible) ||
                collectible.type != CollectibleType.Memory)
                continue;
            var sprite = item.GetComponentInChildren<SpriteRenderer>()?.sprite;
            found.Add(LevelCollectibles.Identify(item.name, sprite != null ? sprite.name : null));
        }

        found.Sort((a, b) => a.CompareTo(b));
        return found;
    }
    void BuildRows(RectTransform window, Font font, List<CollectibleKind> required)
    {
        // Group identical items: one tile per kind, showing the icon with "xN" underneath.
        var order = new List<CollectibleKind>();
        var counts = new Dictionary<CollectibleKind, int>();
        foreach (var item in required)
        {
            if (!counts.ContainsKey(item))
                order.Add(item);
            counts[item] = counts.TryGetValue(item, out int k) ? k + 1 : 1;
        }

        // Horizontal strip of tiles, centred in the window.
        const float tileWidth = 200f;
        const float tileHeight = 250f;
        const float gap = 28f;
        float totalWidth = order.Count * tileWidth + (order.Count - 1) * gap;
        float firstX = -totalWidth * 0.5f + tileWidth * 0.5f;

        var stripGo = NewRect("Items", window);
        var strip = (RectTransform)stripGo.transform;
        strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0.5f, 0.5f);
        strip.anchoredPosition = new Vector2(0f, 6f);
        strip.sizeDelta = new Vector2(totalWidth, tileHeight);

        for (int i = 0; i < order.Count; i++)
        {
            var item = order[i];
            int count = counts[item];

            var tile = NewRect("Item " + i, strip);
            var tileRect = (RectTransform)tile.transform;
            tileRect.anchorMin = tileRect.anchorMax = tileRect.pivot = new Vector2(0.5f, 0.5f);
            tileRect.anchoredPosition = new Vector2(firstX + i * (tileWidth + gap), 0f);
            tileRect.sizeDelta = new Vector2(tileWidth, tileHeight);

            // Icon inside a slot frame, on top.
            var slot = NewRect("Slot", tile.transform).AddComponent<Image>();
            slot.sprite = LoadSprite(SlotSprite);
            slot.type = Image.Type.Sliced;
            slot.rectTransform.anchorMin = slot.rectTransform.anchorMax = slot.rectTransform.pivot = new Vector2(0.5f, 1f);
            slot.rectTransform.anchoredPosition = Vector2.zero;
            slot.rectTransform.sizeDelta = new Vector2(160f, 160f);

            var iconGo = NewRect("Icon", slot.transform);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = LoadSprite(LevelCollectibles.SpriteName(item));
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            icon.rectTransform.sizeDelta = new Vector2(112f, 112f);

            // Count below the icon.
            var countLabel = MakeText(tile.transform, "Count", "x" + count, 64, font, Ink, TextAnchor.MiddleCenter);
            countLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            countLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            countLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            countLabel.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            countLabel.rectTransform.sizeDelta = new Vector2(0f, 72f);
            countLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            countLabel.gameObject.AddComponent<BitmapTextPixelScale>();

            // Small name caption under the count for clarity.
            var name = MakeText(tile.transform, "Name", LevelCollectibles.DisplayName(item), 32, font, PaperDim,
                TextAnchor.MiddleCenter);
            name.rectTransform.anchorMin = new Vector2(0f, 0f);
            name.rectTransform.anchorMax = new Vector2(1f, 0f);
            name.rectTransform.pivot = new Vector2(0.5f, 1f);
            name.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            name.rectTransform.sizeDelta = new Vector2(0f, 34f);
            name.gameObject.AddComponent<BitmapTextPixelScale>();
        }
    }
    // ------------------------------------------------------------ close
    public void Close()
    {
        Time.timeScale = 1f;
        EventSystem.current?.SetSelectedGameObject(null);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------ helpers
    static GameObject NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static Text MakeText(Transform parent, string name, string content, int size, Font font, Color color,
        TextAnchor alignment)
    {
        var go = NewRect(name, parent);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.supportRichText = false;
        return text;
    }

    Button MakeTextButton(Transform parent, string name, Font font)
    {
        var go = NewRect(name, parent);
        var image = go.AddComponent<Image>();
        image.type = Image.Type.Sliced;
        image.sprite = LoadSprite(ButtonNormalSprite);

        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = LoadSprite(ButtonHoverSprite),
            pressedSprite = LoadSprite(ButtonPressedSprite),
        };

        var label = MakeText(go.transform, "Label", "Start", 48, font, Ink, TextAnchor.MiddleCenter);
        Stretch(label.rectTransform);
        label.alignByGeometry = true;   // centred on the letters (the bitmap font has no ascent)
        label.gameObject.AddComponent<BitmapTextPixelScale>();

        return button;
    }
}
