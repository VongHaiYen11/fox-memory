using UnityEngine;

/// Trigger wall behind the chapter-1 gate eagle: turns a jump that clears the bird into a shove back.
public sealed class EagleGateFence : MonoBehaviour
{
    EagleGate gate;

    public void Init(EagleGate owner) => gate = owner;

    void OnTriggerEnter2D(Collider2D other) => TryShove(other);
    void OnTriggerStay2D(Collider2D other) => TryShove(other);

    void TryShove(Collider2D other)
    {
        if (gate == null) return;
        var foxy = other.GetComponentInParent<FoxyController>();
        if (foxy != null) gate.ShoveBack(foxy);
    }
}
