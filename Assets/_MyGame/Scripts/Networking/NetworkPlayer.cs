using Fusion;
using UnityEngine;

[RequireComponent(typeof(PlayerController))]
public class NetworkPlayer : NetworkBehaviour
{
    public static NetworkPlayer Local { get; private set; }

    [Networked] private Vector2 ReplicatedMoveInput { get; set; }
    [Networked] private NetworkBool ReplicatedCrouching { get; set; }
    [Networked] private int AttackCount { get; set; }
    [Networked] private TickTimer AttackHitTimer { get; set; }
    [Networked] public NetworkBool IsKnocked { get; set; }
    [Networked] public NetworkBool HasMedKit { get; set; }

    private int lastAttackCount;

    [SerializeField] private float ghostAttackRange = 3f;
    [SerializeField] private float hitDelay = 0.5f;

    private PlayerController playerController;
    private NetworkCharacterController networkCharacterController;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        networkCharacterController = GetComponent<NetworkCharacterController>();
    }

    public override void Spawned()
    {
        if (!HasInputAuthority)
        {
            return;
        }

        MouseLook mouseLook = Camera.main != null ? Camera.main.GetComponent<MouseLook>() : null;
        if (mouseLook != null)
        {
            mouseLook.player = transform;
            Debug.Log("Camera assigned to local NetworkPlayer: " + gameObject.name);
        }

        Local = this;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Local == this)
        {
            Local = null;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (playerController == null)
        {
            return;
        }

        if (GetInput(out PlayerNetworkInput inputData))
        {
            if (!IsKnocked)
            {
                ReplicatedMoveInput = inputData.Move;

                if (inputData.CrouchPressed)
                {
                    ReplicatedCrouching = !ReplicatedCrouching;
                }

                if (inputData.InteractPressed && Object.HasStateAuthority)
                {
                    TryPickupMedKit();
                }

                if (inputData.HealPressed && Object.HasStateAuthority && HasMedKit)
                {
                    PlayerHealth myHealth = GetComponent<PlayerHealth>();
                    if (myHealth != null)
                    {
                        myHealth.Heal(myHealth.maxHealth);
                        HasMedKit = false;
                        Debug.Log("MedKit used, health restored!");
                    }
                }

                if (inputData.AbilityPressed)
                {
                    if (playerController.GetRole() == PlayerRole.Ghost)
                    {
                        if (Object.HasStateAuthority)
                        {
                            AttackCount++;
                            AttackHitTimer = TickTimer.CreateFromSeconds(Runner, hitDelay);
                        }
                    }
                    else
                    {
                        playerController.UseAbility();
                    }
                }
            }
            else
            {
                ReplicatedMoveInput = Vector2.zero;
            }
        }

        // Hit frame pe damage apply karo
        if (Object.HasStateAuthority && AttackHitTimer.Expired(Runner))
        {
            AttackHitTimer = default;
            foreach (NetworkPlayer other in FindObjectsOfType<NetworkPlayer>())
            {
                if (other == this) continue;
                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist <= ghostAttackRange)
                {
                    PlayerHealth health = other.GetComponent<PlayerHealth>();
                    if (health != null)
                    {
                        health.TakeDamage(1);
                        Debug.Log($"Ghost hit {other.gameObject.name}, dist={dist:F1}");
                    }
                }
            }
        }

        if (networkCharacterController != null)
        {
            playerController.SetCrouching(ReplicatedCrouching);
            playerController.SetNetworkInput(ReplicatedMoveInput);
            networkCharacterController.maxSpeed = playerController.GetSpeed();

            Vector3 moveDirection = new Vector3(ReplicatedMoveInput.x, 0f, ReplicatedMoveInput.y);
            networkCharacterController.Move(moveDirection);
        }
    }

    public override void Render()
    {
        if (playerController == null)
        {
            return;
        }

        playerController.SetNetworkInput(ReplicatedMoveInput);
        playerController.SetCrouching(ReplicatedCrouching);
        playerController.SetKnocked(IsKnocked);

        if (HasInputAuthority && Camera.main != null)
        {
            MouseLook mouseLook = Camera.main.GetComponent<MouseLook>();
            if (mouseLook != null)
                mouseLook.SetKnocked(IsKnocked);
        }

        if (AttackCount != lastAttackCount)
        {
            lastAttackCount = AttackCount;
            playerController.TriggerAttackAnimation();
        }
    }

    private void TryPickupMedKit()
    {
        if (HasMedKit) return;

        MedKit[] medkits = FindObjectsOfType<MedKit>();
        foreach (MedKit kit in medkits)
        {
            float dist = Vector3.Distance(transform.position, kit.transform.position);
            if (dist <= 2f)
            {
                HasMedKit = true;
                Runner.Despawn(kit.Object);
                Debug.Log("MedKit picked up! Press H to heal.");
                break;
            }
        }
    }


    public PlayerController GetPlayerController()
    {
        return playerController;
    }
}
