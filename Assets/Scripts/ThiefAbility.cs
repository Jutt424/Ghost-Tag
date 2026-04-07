using UnityEngine;
using System.Collections;

public class ThiefAbility : Ability
{
    public float boostSpeed = 10f;
    public float duration = 3f;

    public override void Use(GameObject player)
    {
        if (!canUse) return;
        base.Use(player);

        PlayerController pc = player.GetComponent<PlayerController>();
        if (pc != null)
        {
            StartCoroutine(SpeedBoost(pc));
        }
    }

    IEnumerator SpeedBoost(PlayerController pc)
    {
        float originalSpeed = pc.GetSpeed();

        pc.SetSpeed(boostSpeed);
        yield return new WaitForSeconds(duration);

        pc.SetSpeed(originalSpeed);
    }
}