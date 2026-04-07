using UnityEngine;
using System.Collections;

public class MagicianAbility : Ability
{
    public float decoyDuration = 10f;

    private void Awake()
    {
        cooldown = 30f;
    }

    public override void Use(GameObject player)
    {
        if (!canUse) return;
        base.Use(player);
        StartCoroutine(SpawnDecoy(player));
    }

    IEnumerator SpawnDecoy(GameObject player)
    {
        // Clone banao wahi jagah
        GameObject decoy = Instantiate(player, player.transform.position, player.transform.rotation);

        // Clone ke scripts band karo
        PlayerController pc = decoy.GetComponent<PlayerController>();
        if (pc != null) pc.enabled = false;

        CharacterController cc = decoy.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        PlayerHealth ph = decoy.GetComponent<PlayerHealth>();
        if (ph != null) ph.enabled = false;

        // Clone ka UI (healthbar, ability button) band karo
        Canvas[] canvases = decoy.GetComponentsInChildren<Canvas>();
        foreach (Canvas c in canvases) c.enabled = false;

        decoy.name = "MagicianDecoy";

        // Real player invisible karo (sirf renderers band karo)
        SkinnedMeshRenderer[] renderers = player.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer r in renderers) r.enabled = false;

        // Duration ke baad — real player visible, decoy destroy
        yield return new WaitForSeconds(decoyDuration);

        foreach (SkinnedMeshRenderer r in renderers) r.enabled = true;
        Destroy(decoy);
    }
}