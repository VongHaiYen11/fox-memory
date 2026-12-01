using UnityEngine;

/// Spikes: hurts Foxy (and knocks them up and away) while they touch the trigger collider.
public class Hazard : MonoBehaviour
{
    [Tooltip("Blood Foxy loses per hit (out of 100). Foxy is briefly invulnerable after a hit, so standing " +
             "on spikes does not drain blood every frame.")]
    public int damage = 30;

    void OnTriggerStay2D(Collider2D other)
    {
        var foxy = other.GetComponentInParent<FoxyController>();
        if (foxy == null) return;
        float side = Mathf.Sign(foxy.transform.position.x - transform.position.x);
        foxy.TakeDamage(damage, side == 0 ? 1 : side);
    }
}
