using UnityEngine;

public class Ghost : MonoBehaviour
{
    public Transform player;
    public float moveSpeed = 3f;
    public float stopDistance = 2f;
    public float rotationSpeed = 5f;
    public float gravity = -20f;
    public Animator animator;

    private CharacterController controller;
    private Rigidbody rb;
    private float verticalVelocity;
    private float groundedY;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        groundedY = transform.position.y;

        if (animator == null)
            animator = GetComponent<Animator>();
    }

    private void Update()
    {
        if (player == null || controller == null) return;

        Vector3 targetPosition = player.position;
        targetPosition.y = transform.position.y;

        Vector3 direction = targetPosition - transform.position;
        float distance = direction.magnitude;
        bool shouldMove = distance > stopDistance;
        Vector3 moveDirection = shouldMove ? direction.normalized : Vector3.zero;

        MoveCharacter(moveDirection);

        if (animator != null)
        {
            animator.SetFloat("speed", shouldMove ? 1f : 0f);
        }

        Vector3 lookDirection = player.position - transform.position;
        lookDirection.y = 0f;

        if (lookDirection != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
    }

    private void MoveCharacter(Vector3 moveDirection)
    {
        if (controller != null)
        {
            ApplyGravity();

            Vector3 movement = moveDirection * moveSpeed;
            movement.y = verticalVelocity;
            controller.Move(movement * Time.deltaTime);
            groundedY = transform.position.y;
            return;
        }

        Vector3 nextPosition = transform.position + moveDirection * moveSpeed * Time.deltaTime;
        nextPosition.y = groundedY;

        if (rb != null && !rb.isKinematic)
        {
            rb.MovePosition(nextPosition);
            return;
        }

        transform.position = nextPosition;
    }

    private void ApplyGravity()
    {
        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
            return;
        }

        verticalVelocity += gravity * Time.deltaTime;
    }
}
