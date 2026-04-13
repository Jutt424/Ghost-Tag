using UnityEngine;

public class GhostAttack : MonoBehaviour
{
    public Transform player;
    public PlayerHealth playerHealth;

    public Animator animator;

    public float attackRange = 2f;
    public int damage = 1;
    public float attackCooldown = 1.5f;

    private float nextAttackTime;

    private void Update()
    {
        if (player == null || playerHealth == null) return;

        float distance = Vector3.Distance(transform.position, player.position);

        if (distance <= attackRange && Time.time >= nextAttackTime)
        {
            AttackPlayer();
            nextAttackTime = Time.time + attackCooldown;
        }
    }

    void AttackPlayer()
    {
        Debug.Log("Trigger Sent");
        animator.SetTrigger("attack");
        playerHealth.TakeDamage(damage);
    }
}