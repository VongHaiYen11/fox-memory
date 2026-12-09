using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

internal sealed class StoryKeyboardInput : BaseInput
{
    public override string compositionString => string.Empty;
    public override IMECompositionMode imeCompositionMode { get; set; }
    public override Vector2 compositionCursorPos { get; set; }
    public override bool touchSupported => Touchscreen.current != null;
}
