using UnityEngine;
using System.Collections;

public abstract class Ability : MonoBehaviour
{
    public float cooldown = 5f;
    protected bool canUse = true;
    protected float remainingCooldown = 0f;

    public virtual void Use(GameObject player)
    {
        if (!canUse) return;
        canUse = false;
        remainingCooldown = cooldown;
        StartCoroutine(CooldownRoutine());
    }

    protected IEnumerator CooldownRoutine()
    {
        while (remainingCooldown > 0f)
        {
            remainingCooldown -= Time.deltaTime;
            yield return null;
        }
        remainingCooldown = 0f;
        canUse = true;
    }

    public virtual float GetCooldownProgress()
    {
        return canUse ? 0f : remainingCooldown / cooldown;
    }

    public virtual float GetRemainingCooldown()
    {
        return remainingCooldown;
    }
}
