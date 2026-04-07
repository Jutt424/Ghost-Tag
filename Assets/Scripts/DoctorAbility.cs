using UnityEngine;

public class DoctorAbility : Ability
{
    public int healAmount = 1;

    private void Awake()
    {
        cooldown = 10f;
    }

    public override void Use(GameObject player)
    {
        if (!canUse) return;
        base.Use(player);

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health == null) return;

        if (health.currentHealth < health.maxHealth)
        {
            health.currentHealth += healAmount;
            if (health.currentHealth > health.maxHealth)
                health.currentHealth = health.maxHealth;

            health.UpdateHealthBar();
            Debug.Log("Doctor healed! Health: " + health.currentHealth);
        }
        else
        {
            Debug.Log("Health already full!");
        }
    }
}
