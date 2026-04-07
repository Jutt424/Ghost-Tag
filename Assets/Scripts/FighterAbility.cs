using UnityEngine;
using System.Collections;

public class FighterAbility : Ability
{
    public float punchRange = 2f;
    public int punchDamage = 1;

    private void Awake()
    {
        cooldown = 3f;
    }

    public override void Use(GameObject player)
    {
        if (!canUse) return;
        base.Use(player);
        StartCoroutine(Punch(player));
    }

    IEnumerator Punch(GameObject player)
    {
        // Sab players ko check karo range mein
        PlayerHealth[] allPlayers = FindObjectsOfType<PlayerHealth>();

        foreach (PlayerHealth target in allPlayers)
        {
            if (target.gameObject == player) continue;

            float dist = Vector3.Distance(player.transform.position, target.transform.position);

            if (dist <= punchRange)
            {
                target.TakeDamage(punchDamage);
                Debug.Log("Fighter ne punch kiya: " + target.gameObject.name);
            }
        }

        yield return null;
    }
}
