using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// "Any key or button" for the opening cinematic: a keyboard key, a mouse button, a touch or a gamepad button
/// pressed this frame.
public static class CinematicInput
{
    public static bool AnyPressedThisFrame()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            return true;

        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            return true;

        var touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            return true;

        foreach (var gamepad in Gamepad.all)
            foreach (var control in gamepad.allControls)
                if (control is ButtonControl button && !button.synthetic && button.wasPressedThisFrame)
                    return true;

        return false;
    }
}
