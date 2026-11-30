using UnityEngine;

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
            challenge.DiscoverHint(index);
    }
}
