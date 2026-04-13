using Fusion;
using UnityEngine;

public class MedKit : NetworkBehaviour
{
    [SerializeField] private float pickupRange = 2f;

    [Networked] public NetworkBool IsPickedUp { get; set; }

    public float PickupRange => pickupRange;

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, pickupRange);
    }
}
