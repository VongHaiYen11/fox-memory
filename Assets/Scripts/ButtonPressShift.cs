using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The kit's "pressed" button sprites draw the button face lower (2 kit pixels); this moves the button's label down
/// with it while the button is held, so the whole button looks pushed in. PressThen also shows the press when the
/// button is chosen with Enter (which has no pressed state of its own) before running the action.
[RequireComponent(typeof(Button))]
public sealed class ButtonPressShift : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
    IPointerEnterHandler
{
    /// Canvas units the label moves down (2 kit pixels of a 48 px kit sprite drawn at 1 unit per sprite pixel).
    public float shift = 6f;
    public float holdSeconds = 0.15f;

    RectTransform label;
    Vector2 rest;
    bool down, inside, held;

    void Awake()
    {
        label = transform.Find("Label") as RectTransform;
        if (label) rest = label.anchoredPosition;
    }

    public void OnPointerDown(PointerEventData e) { down = true; inside = true; Apply(); }
    public void OnPointerUp(PointerEventData e) { down = false; Apply(); }
    public void OnPointerExit(PointerEventData e) { inside = false; Apply(); }
    public void OnPointerEnter(PointerEventData e) { inside = true; Apply(); }

    void Apply()
    {
        if (label) label.anchoredPosition = rest + (held || (down && inside) ? Vector2.down * shift : Vector2.zero);
    }

    /// Shows the button pressed for a moment (sprite and label), then runs then.
    public void PressThen(Action then) => StartCoroutine(Press(then));

    IEnumerator Press(Action then)
    {
        var button = GetComponent<Button>();
        var image = button.targetGraphic as Image;
        if (image && button.spriteState.pressedSprite)
        {
            button.transition = Selectable.Transition.None;   // keep the pressed sprite while it shows
            image.sprite = button.spriteState.pressedSprite;
        }
        held = true;
        Apply();
        yield return new WaitForSecondsRealtime(holdSeconds);
        then?.Invoke();
    }
}
