using UnityEngine;
using UnityEngine.UI;
using Fusion;

public class PlayerHealth : NetworkBehaviour
{
    public int maxHealth = 2;

    [Networked, OnChangedRender(nameof(OnHealthChanged))]
    public int currentHealth { get; set; }

    public Image healthBarFill;

    public override void Spawned()
    {
        if (Object.HasStateAuthority)
        {
            currentHealth = maxHealth;
        }

        if (Object.HasInputAuthority && healthBarFill == null)
        {
            GameObject hb = GameObject.Find("Healthbar");
            if (hb != null)
                healthBarFill = hb.GetComponent<Image>();
        }

        UpdateHealthBar();
    }

    public void Heal(int amount)
    {
        if (!Object.HasStateAuthority) return;
        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        Debug.Log($"[Health] {gameObject.name} healed → {currentHealth}/{maxHealth}");
    }

    public void TakeDamage(int damage)
    {
        if (!Object.HasStateAuthority) return;

        currentHealth -= damage;
        Debug.Log($"[Health] {gameObject.name} took {damage} damage → {currentHealth}/{maxHealth}");

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            NetworkPlayer np = GetComponent<NetworkPlayer>();
            if (np != null) np.IsKnocked = true;
            Debug.Log("Player Knocked: " + gameObject.name);
        }
    }

    private void OnHealthChanged()
    {
        Debug.Log($"[Health] OnChangedRender → {gameObject.name} = {currentHealth}/{maxHealth}");
        UpdateHealthBar();
    }

    public void UpdateHealthBar()
    {
        if (healthBarFill != null)
            healthBarFill.fillAmount = (float)currentHealth / maxHealth;
    }
}
