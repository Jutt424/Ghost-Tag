using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public enum PlayerRole
{
    Thief,
    Magician,
    Doctor,
    Fighter,
    GuardBoy,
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

    [Header("Role System")]
    [SerializeField] private PlayerRole role;
    [SerializeField] private Ability ability;

    public static Vector2 input;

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
    }

    private void Update()
    {
        ApplyGravity();
        ApplyMovement();
        UpdateAnimation();

        if(Input.GetKeyDown(KeyCode.E))
        {
            ability?.Use(gameObject);
        }
    }


    private void ApplyMovement()
    {
        Vector3 move = new Vector3(Joystick.input.x, 0, Joystick.input.y);

        if (Camera.main != null)
        {
            Vector3 forward = Camera.main.transform.forward;
            Vector3 right = Camera.main.transform.right;

            forward.y = 0;
            right.y = 0;

            forward.Normalize();
            right.Normalize();

            move = forward * Joystick.input.y + right * Joystick.input.x;
        }

        move = move.normalized;

        controller.Move(move * speed * Time.deltaTime);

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
        float moveAmount = new Vector2(Joystick.input.x, Joystick.input.y).magnitude;
        animator.SetFloat("Speed", moveAmount, 0.1f, Time.deltaTime);
        moveAmount = Mathf.Clamp01(moveAmount);

    }

    // 🎮 INPUT SYSTEM
    public void OnMove(InputAction.CallbackContext context)
    {
        Joystick.input = context.ReadValue<Vector2>();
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
            speed = 3.5f;
            if (health != null)
            {
                health.maxHealth = 3;
                health.currentHealth = 3;
                health.UpdateHealthBar();
            }
        }
    }

    public void UseAbility()
    {
        ability?.Use(gameObject);
    }

    public Ability GetAbility()
    {
        return ability;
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
