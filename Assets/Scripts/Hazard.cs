using UnityEngine;

/// Spikes: hurts Foxy (and knocks them up and away) while they touch the trigger collider.
public class Hazard : MonoBehaviour
{
    void OnTriggerStay2D(Collider2D other)
    {
        var foxy = other.GetComponentInParent<FoxyController>();
        if (foxy == null) return;
        float side = Mathf.Sign(foxy.transform.position.x - transform.position.x);
        foxy.TakeDamage(side == 0 ? 1 : side);
    }
}
