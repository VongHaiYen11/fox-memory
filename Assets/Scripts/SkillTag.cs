using UnityEngine;
using UnityEngine.UI;

/// Above Foxy's head (below while upside down) while a shop skill is active: for each skill a wood nametag with the item's icon and the
/// skill's name, and under it a cream plate with a clock and the seconds left. Two skills at once sit side by
/// side. Created by FoxyController the first time a skill is used.
public sealed class SkillTag : MonoBehaviour
{
    static readonly string[] Names = { "Flying", "Gravity Flip", "Shield", "Sword" };
    static readonly string[] Icons = { "item_redpotion", "item_greenpotion", "item_shield", "item_sword" };
    static readonly Color Ink = new Color32(66, 38, 34, 255);
    static readonly Color RedInk = new Color32(150, 30, 30, 255);
    const float WarnSeconds = 3f;      // the last seconds: the tag blinks between its own colours and red
    const float BlinkPeriod = 0.5f;

    const float Unit = 2f / 3f;      // a 48 px kit sprite (3 px per kit pixel) at 2 canvas units per kit pixel
    const float TagHeight = 30f, PlateHeight = 28f, Gap = 2f, Spacing = 10f;
    const float AboveHead = 0.35f;   // world units between the top of Foxy's sprite and the tags

    FoxyController foxy;
    SpriteRenderer body;
    RectTransform canvasRect, row;
    readonly RectTransform[] entries = new RectTransform[ShopInventory.ItemCount];
    readonly Text[] timers = new Text[ShopInventory.ItemCount];
    readonly int[] shownSeconds = new int[ShopInventory.ItemCount];
    readonly Image[] tags = new Image[ShopInventory.ItemCount], plates = new Image[ShopInventory.ItemCount];
    readonly Text[] names = new Text[ShopInventory.ItemCount];
    readonly bool[] red = new bool[ShopInventory.ItemCount];
    Sprite tagSprite, plateSprite, tagRed, plateRed;
    Font font;

    public static void For(FoxyController foxy)
    {
        if (foxy.GetComponentInChildren<SkillTag>() != null) return;
        var go = new GameObject("Skill Tags", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(foxy.transform, false);
        go.AddComponent<SkillTag>().Build(foxy);
    }

    void Build(FoxyController owner)
    {
        foxy = owner;
        body = owner.GetComponent<SpriteRenderer>();
        font = Resources.Load<Font>("ShopUI/Monogram Bitmap");
        tagSprite = Resources.Load<Sprite>("ShopUI/nametag_wood");
        plateSprite = Resources.Load<Sprite>("ShopUI/textfield_cream");
        tagRed = Resources.Load<Sprite>("ShopUI/nametag_red");
        plateRed = Resources.Load<Sprite>("ShopUI/textfield_red");

        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;   // over the level and HUD, under every dialog
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;
        canvasRect = (RectTransform)transform;

        row = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(canvasRect, false);
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
        row.pivot = new Vector2(0.5f, 0f);

        for (int i = 0; i < entries.Length; i++)
        {
            entries[i] = BuildEntry(i);
            entries[i].gameObject.SetActive(false);
            shownSeconds[i] = -1;
        }
    }

    RectTransform BuildEntry(int item)
    {
        float nameWidth = Names[item].Length * 12f;   // monospace: 6 font pixels per letter at 2 units each
        var iconSprite = Resources.Load<Sprite>("ShopUI/" + Icons[item]);
        Vector2 iconSize = iconSprite ? iconSprite.rect.size * Unit : new Vector2(22f, 22f);
        float width = 8f + iconSize.x + 6f + nameWidth + 10f;

        var entry = new GameObject(Names[item], typeof(RectTransform)).GetComponent<RectTransform>();
        entry.SetParent(row, false);
        entry.anchorMin = entry.anchorMax = new Vector2(0f, 0f);
        entry.pivot = Vector2.zero;
        entry.sizeDelta = new Vector2(width, TagHeight + Gap + PlateHeight);

        // Nametag: icon + name
        var tag = Frame(entry, "Nametag", "nametag_wood", new Vector2(0f, PlateHeight + Gap), new Vector2(width, TagHeight));
        var icon = NewImage(tag, "Icon", iconSprite, new Vector2(8f, (TagHeight - iconSize.y) * 0.5f), iconSize);
        icon.preserveAspect = true;
        tags[item] = tag.GetComponent<Image>();
        names[item] = NewText(tag, "Name", Names[item], new Vector2(8f + iconSize.x + 6f, 0f), new Vector2(nameWidth + 4f, TagHeight));

        // Plate below: clock + seconds left, centred under the tag
        var clockSprite = Resources.Load<Sprite>("ShopUI/icon_clock");
        Vector2 clockSize = clockSprite ? clockSprite.rect.size * Unit : new Vector2(20f, 18f);
        float plateWidth = 8f + clockSize.x + 6f + 36f + 8f;
        var plate = Frame(entry, "Timer", "textfield_cream", new Vector2((width - plateWidth) * 0.5f, 0f),
            new Vector2(plateWidth, PlateHeight));
        NewImage(plate, "Clock", clockSprite, new Vector2(8f, (PlateHeight - clockSize.y) * 0.5f), clockSize)
            .preserveAspect = true;
        plates[item] = plate.GetComponent<Image>();
        timers[item] = NewText(plate, "Seconds", "", new Vector2(8f + clockSize.x + 6f, 0f), new Vector2(40f, PlateHeight));
        return entry;
    }

    void LateUpdate()
    {
        if (foxy == null) return;
        var cam = Camera.main;
        float x = 0f;
        bool any = false;
        for (int i = 0; i < entries.Length; i++)
        {
            float left = foxy.SkillTimeLeft((ShopItem)i);
            bool on = left > 0f && !foxy.IsDead;
            if (entries[i].gameObject.activeSelf != on) entries[i].gameObject.SetActive(on);
            if (!on) { shownSeconds[i] = -1; SetRed(i, false); continue; }

            SetRed(i, left <= WarnSeconds && Mathf.Repeat(left, BlinkPeriod) < BlinkPeriod * 0.5f);

            int seconds = Mathf.CeilToInt(left);
            if (seconds != shownSeconds[i])
            {
                shownSeconds[i] = seconds;
                timers[i].text = seconds + "s";
            }
            entries[i].anchoredPosition = new Vector2(x, 0f);
            x += entries[i].sizeDelta.x + Spacing;
            any = true;
        }
        if (!any || cam == null || body == null) return;

        row.sizeDelta = new Vector2(x - Spacing, TagHeight + Gap + PlateHeight);
        var b = body.bounds;
        // Upside down (green potion) Foxy hangs from the ceiling: the tags go below, where they can be seen.
        bool below = foxy.IsGravityFlipped;
        row.pivot = new Vector2(0.5f, below ? 1f : 0f);
        var head = new Vector3(b.center.x, below ? b.min.y - AboveHead : b.max.y + AboveHead, 0f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, cam.WorldToScreenPoint(head), null,
            out var local);
        row.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
    }

    /// The tag and plate in red (with red ink) or in their own wood / cream.
    void SetRed(int i, bool on)
    {
        if (red[i] == on || tagRed == null || plateRed == null) return;
        red[i] = on;
        tags[i].sprite = on ? tagRed : tagSprite;
        plates[i].sprite = on ? plateRed : plateSprite;
        names[i].color = timers[i].color = on ? RedInk : Ink;
    }

    static RectTransform Frame(RectTransform parent, string name, string sprite, Vector2 position, Vector2 size)
    {
        var image = NewImage(parent, name, Resources.Load<Sprite>("ShopUI/" + sprite), position, size);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.5f;   // 2 canvas units per kit pixel, like the HUD
        return image.rectTransform;
    }

    static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rt = image.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    Text NewText(RectTransform parent, string name, string value, Vector2 position, Vector2 size)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rt = text.rectTransform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        text.font = font;
        text.fontSize = 32;
        text.alignment = TextAnchor.MiddleLeft;
        text.alignByGeometry = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.color = Ink;
        text.text = value;
        text.raycastTarget = false;
        text.supportRichText = false;
        text.gameObject.AddComponent<BitmapTextPixelScale>();
        return text;
    }
}
