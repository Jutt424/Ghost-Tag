using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using Fusion;

public enum PlayerRole
{
    Thief,
    Magician,
    Doctor,
    Fighter,
    GuardBoy,
    Ghost
}

public class PlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController controller;
    [SerializeField] private Animator animator;

    [Header("Movement")]
    [SerializeField] private float speed = 5f;
    [SerializeField] private float rotationSpeed = 10f;

    [Header("Gravity")]
    private float gravity = -9.81f;
    [SerializeField] private float gravityMultiplier = 3f;
    private float velocityY;

    [Header("Jump")]
    [SerializeField] private float jumpPower = 5f;
    [SerializeField] private int maxJumps = 2;
    private int jumpCount;
    public Transform character;

    [Header("Crouch")]
    [SerializeField] private float crouchHeight = 1.1f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private KeyCode crouchKey = KeyCode.C;
    private bool isCrouching;
    private float standingHeight;
    private Vector3 standingCenter;
    private float defaultSpeed;

    [Header("Ghost Attack")]
    [SerializeField] private float ghostAttackRange = 3f;


    [Header("Role System")]
    [SerializeField] private PlayerRole role;
    [SerializeField] private Ability ability;

    private Vector2 networkMoveInput;
    private Vector2 localMoveInput;

    private void Start()
    {
        AssignAbility();
        ApplyRoleStats();
    }

    private void Awake()
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (controller != null)
        {
            standingHeight = controller.height;
            standingCenter = controller.center;
        }

        defaultSpeed = speed;
    }

    private void Update()
    {
        if (IsSpawnedNetworkObject())
        {
            UpdateAnimation();
            return;
        }

        UpdateInputSource();
        ApplyGravity();
        ApplyMovement();
        UpdateAnimation();
    }

    private void UpdateInputSource()
    {
        if (IsSpawnedNetworkObject())
        {
            return;
        }

        Vector2 move = Joystick.input;

        if (move == Vector2.zero)
        {
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            move = new Vector2(x, y);
        }

        localMoveInput = Vector2.ClampMagnitude(move, 1f);

        if (Input.GetKeyDown(crouchKey))
        {
            ToggleCrouch();
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            UseAbility();
        }
    }

    private bool IsSpawnedNetworkObject()
    {
        return TryGetComponent(out NetworkObject networkObject) && networkObject != null && networkObject.Runner != null;
    }

    private Vector2 GetCurrentMoveInput()
    {
        return IsSpawnedNetworkObject() ? networkMoveInput : localMoveInput;
    }


    private void ApplyMovement()
    {
        Vector2 currentMoveInput = GetCurrentMoveInput();
        Vector3 move = new Vector3(currentMoveInput.x, 0, currentMoveInput.y);

        if (Camera.main != null)
        {
            Vector3 forward = Camera.main.transform.forward;
            Vector3 right = Camera.main.transform.right;

            forward.y = 0;
            right.y = 0;

            forward.Normalize();
            right.Normalize();

            move = forward * currentMoveInput.y + right * currentMoveInput.x;
        }

        float inputMagnitude = Mathf.Clamp01(currentMoveInput.magnitude);
        move = move.magnitude > 0.01f ? move.normalized : Vector3.zero;

        controller.Move(move * speed * inputMagnitude * Time.deltaTime);

        // 🔥 ROTATION (FIXED)
        if (move.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(move);

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }
    }

    // 🌍 GRAVITY
    private void ApplyGravity()
    {
        if (IsGrounded() && velocityY < 0)
        {
            velocityY = -2f;
        }
        else
        {
            velocityY += gravity * gravityMultiplier * Time.deltaTime;
        }

        controller.Move(Vector3.up * velocityY * Time.deltaTime);
    }

    // 🎬 ANIMATION
    private void UpdateAnimation()
    {
        if (animator == null)
        {
            return;
        }

        float moveAmount = GetCurrentMoveInput().magnitude;
        animator.SetFloat("Speed", moveAmount, 0.1f, Time.deltaTime);

        if (role != PlayerRole.Ghost)
        {
            float crouchBlend = isCrouching && moveAmount > 0.05f ? 1f : 0f;
            animator.SetFloat("crouchSpeed", crouchBlend, 0.05f, Time.deltaTime);
            animator.SetBool("isCrouch", isCrouching);
        }
    }

    // 🎮 INPUT SYSTEM
    public void OnMove(InputAction.CallbackContext context)
    {
        // Fusion input pipeline is used for gameplay movement.
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (!context.started) return;

        if (!IsGrounded() && jumpCount >= maxJumps) return;

        if (jumpCount == 0)
            StartCoroutine(ResetJump());

        velocityY = jumpPower;
        jumpCount++;
    }

    private IEnumerator ResetJump()
    {
        yield return new WaitUntil(() => !IsGrounded());
        yield return new WaitUntil(() => IsGrounded());
        jumpCount = 0;
    }

    private bool IsGrounded()
    {
        return controller.isGrounded;
    }

    void AssignAbility()
    {
        switch (role)
        {
            case PlayerRole.Thief:
                ability = gameObject.AddComponent<ThiefAbility>();
                break;
            case PlayerRole.Magician:
                ability = gameObject.AddComponent<MagicianAbility>();
                break;
            case PlayerRole.Doctor:
                ability = gameObject.AddComponent<DoctorAbility>();
                break;
            case PlayerRole.Fighter:
                ability = gameObject.AddComponent<FighterAbility>();
                break;
            case PlayerRole.GuardBoy:
                ability = gameObject.AddComponent<GuardBoyAbility>();
                break;
        }
    }

    void ApplyRoleStats()
    {
        PlayerHealth health = GetComponent<PlayerHealth>();

        if (role == PlayerRole.Fighter)
        {
            defaultSpeed = 3.5f;
            speed = defaultSpeed;
            if (health != null)
            {
                health.maxHealth = 3;
                health.currentHealth = 3;
                health.UpdateHealthBar();
            }
        }
    }

    public void ToggleCrouch()
    {
        if (controller == null)
        {
            return;
        }

        SetCrouching(!isCrouching);
    }

    public void SetCrouching(bool crouching)
    {
        if (controller == null)
        {
            return;
        }

        isCrouching = crouching;
        speed = isCrouching ? crouchSpeed : defaultSpeed;

        float targetHeight = isCrouching ? crouchHeight : standingHeight;
        controller.height = targetHeight;

        Vector3 targetCenter = standingCenter;
        targetCenter.y = targetHeight * 0.5f;
        controller.center = targetCenter;
    }

    public bool IsCrouching()
    {
        return isCrouching;
    }

    public void UseAbility()
    {
        if (role == PlayerRole.Ghost)
        {
            GhostAttack();
        }
        else
        {
            ability?.Use(gameObject);
        }
    }

    private void GhostAttack()
    {
        // Damage is handled by NetworkPlayer.FixedUpdateNetwork (server-authoritative)
    }

    public void TriggerAttackAnimation()
    {
        if (animator != null)
            animator.SetTrigger("attack");
    }

    public void SetKnocked(bool knocked)
    {
        if (animator != null && role != PlayerRole.Ghost)
            animator.SetBool("isKnocked", knocked);

        if (controller != null)
        {
            if (knocked)
            {
                controller.height = 0.3f;
                controller.center = new Vector3(0, 0.15f, 0);
            }
            else
            {
                controller.height = standingHeight;
                controller.center = standingCenter;
            }
        }
    }

    public void SetNetworkInput(Vector2 moveInput)
    {
        networkMoveInput = moveInput;
    }

    public Ability GetAbility()
    {
        return ability;
    }

    public PlayerRole GetRole()
    {
        return role;
    }

    public float GetSpeed()
    {
        return speed;
    }

    public void SetSpeed(float newSpeed)
    {
        speed = newSpeed;
    }
}
