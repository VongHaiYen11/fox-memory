using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class EndlessLeaderboardPanel : MonoBehaviour
{
    private const string Art = "ShopUI/";
    private static readonly Color Ink = new Color32(43, 28, 25, 255);
    private static readonly Color MutedInk = new Color32(113, 83, 66, 255);

    private Font font;
    private Action onClose;

    internal static void Show(Transform parent, Action onClose)
    {
        var panel = new GameObject("Endless Leaderboard", typeof(RectTransform), typeof(EndlessLeaderboardPanel));
        panel.transform.SetParent(parent, false);
        panel.GetComponent<EndlessLeaderboardPanel>().Build(onClose);
    }

    private void Build(Action close)
    {
        onClose = close;
        font = Resources.Load<Font>(Art + "Monogram Bitmap") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var dim = gameObject.AddComponent<Image>();
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.color = new Color32(14, 9, 11, 185);

        var window = Frame(transform, "Leaderboard Window", "window_cream", 0, 0, 820, 710).rectTransform;
        Label(window, "Title", "Top 5 Distances", 112, 0, 263, 688, 136);
        var scores = EndlessLeaderboard.Read();
        Label(window, "Subtitle", scores.Count > 0 ? "Endless Run - Local records" : "No finished Endless runs yet",
            48, 0, 165, 682, 48).color = MutedInk;

        for (int index = 0; index < EndlessLeaderboard.Capacity; index++)
        {
            var row = Frame(window, $"Rank {index + 1}", "slot_cream_normal", 0, 111 - index * 63, 602, 54).rectTransform;
            Label(row, "Place", $"#{index + 1}", 48, -242, 0, 72, 50);
            bool hasScore = index < scores.Count;
            Label(row, "Distance", hasScore ? $"{scores[index]} m" : "--", 48, 18, 0, 430, 50).color =
                hasScore ? Ink : MutedInk;
        }

        var backImage = Frame(window, "Leaderboard Back", "button_cream_normal", 0, -250, 274, 98);
        backImage.raycastTarget = true;
        var back = backImage.gameObject.AddComponent<Button>();
        back.targetGraphic = backImage;
        back.transition = Selectable.Transition.SpriteSwap;
        back.spriteState = new SpriteState
        {
            highlightedSprite = Resources.Load<Sprite>(Art + "button_cream_hover"),
            pressedSprite = Resources.Load<Sprite>(Art + "button_cream_pressed"),
            selectedSprite = Resources.Load<Sprite>(Art + "button_cream_hover")
        };
        back.onClick.AddListener(Close);
        Label(backImage.transform, "Label", "Back", 80, 0, 0, 248, 88);
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Close();
    }

    private void Close()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
        onClose?.Invoke();
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static Image Frame(Transform parent, string name, string sprite, float x, float y, float width, float height)
    {
        var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>(Art + sprite);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    private Text Label(Transform parent, string name, string content, int size, float x, float y, float width, float height)
    {
        var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Ink;
        text.text = content;
        text.raycastTarget = false;
        text.gameObject.AddComponent<BitmapTextPixelScale>();
        return text;
    }
}
