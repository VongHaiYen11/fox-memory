using UnityEngine;

/// The invisible trigger around one hint sign in Level 1. Walking into it shows the lock prompt
/// (lock icon + Open hint button) above the sign; walking away hides it again.
public sealed class Level1ChallengeHint : MonoBehaviour
{
    private Level1Challenge challenge;
    private int index;

    internal void Initialize(Level1Challenge owner, int hintIndex)
    {
        challenge = owner;
        index = hintIndex;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<FoxyController>();
        if (player != null && !player.IsDead)
            challenge.EnterHint(index);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<FoxyController>() != null)
            challenge.ExitHint(index);
    }
}
