using UnityEngine;

public class MouseLook : MonoBehaviour
{
    public Transform player;
    public float sensitivity = 120f;
    public Vector3 offset = new Vector3(0.28f, 1.3f, -0.95f);
    public float rotationSmoothTime = 0.08f;
    public float lookHeight = 1.42f;
    public float collisionRadius = 0.3f;
    public float collisionBuffer = 0.15f;
    public float minDistanceFromTarget = 0.48f;
    public LayerMask collisionMask = ~0;
    public float mobileTouchScale = 0.055f;
    public float mobileInputSmoothTime = 0.06f;
    public float mobileInputDeadzone = 0.1f;
    public float positionLerpSpeed = 18f;
    public float knockedLookHeight = 0.25f;

    private bool isKnocked = false;
    private float xRotation = 18f;
    private float yRotation;
    private float currentYRotation;
    private float rotationVelocity;
    private float smoothedInputX;
    private float inputVelocity;

    // track which finger is the "look" finger
    private int lookFingerId = -1;

    public void SetKnocked(bool knocked)
    {
        isKnocked = knocked;
    }

    private void Awake()
    {
        if (player == null)
        {
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            if (controller != null)
                player = controller.transform;
        }
        currentYRotation = yRotation;
    }

    private void LateUpdate()
    {
        if (player == null) return;

        float rawInputX = 0f;
        bool anyTouchActive = Input.touchCount > 0;

        if (anyTouchActive)
        {
            // Release look finger if it lifted
            if (lookFingerId != -1)
            {
                bool stillActive = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.fingerId == lookFingerId)
                    {
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                            break;
                        stillActive = true;
                        if (t.phase == TouchPhase.Moved)
                            rawInputX = t.deltaPosition.x * mobileTouchScale;
                        break;
                    }
                }
                if (!stillActive) lookFingerId = -1;
            }

            // Assign a new look finger from right-side touches
            if (lookFingerId == -1)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began && t.position.x > Screen.width * 0.5f)
                    {
                        lookFingerId = t.fingerId;
                        break;
                    }
                }
            }

            // Always treat as touch mode when ANY touch is present — never fall through to Mouse X
            if (Mathf.Abs(rawInputX) < mobileInputDeadzone)
                rawInputX = 0f;

            smoothedInputX = Mathf.SmoothDamp(
                smoothedInputX,
                rawInputX,
                ref inputVelocity,
                mobileInputSmoothTime
            );
        }
        else
        {
            // PC: no touches at all
            lookFingerId = -1;
            smoothedInputX = Input.GetAxis("Mouse X");
            inputVelocity = 0f;
        }

        yRotation += smoothedInputX * sensitivity * Time.deltaTime;

        xRotation = 18f;
        currentYRotation = Mathf.SmoothDampAngle(
            currentYRotation,
            yRotation,
            ref rotationVelocity,
            rotationSmoothTime
        );

        Quaternion rotation = Quaternion.Euler(xRotation, currentYRotation, 0f);
        float currentLookHeight = isKnocked ? knockedLookHeight : lookHeight;
        Vector3 lookTarget = player.position + Vector3.up * currentLookHeight;
        Vector3 pivotOffset = offset - new Vector3(0f, currentLookHeight, 0f);
        Vector3 desiredPosition = lookTarget + rotation * pivotOffset;
        Vector3 cameraDirection = desiredPosition - lookTarget;
        float desiredDistance = cameraDirection.magnitude;

        Vector3 finalPosition = desiredPosition;

        if (desiredDistance > 0.001f)
        {
            cameraDirection /= desiredDistance;

            // Single SphereCast — no while loop
            if (Physics.SphereCast(
                    lookTarget,
                    collisionRadius,
                    cameraDirection,
                    out RaycastHit hit,
                    desiredDistance,
                    collisionMask,
                    QueryTriggerInteraction.Ignore))
            {
                float adjustedDistance = Mathf.Clamp(
                    hit.distance - collisionBuffer,
                    minDistanceFromTarget,
                    desiredDistance
                );
                finalPosition = lookTarget + cameraDirection * adjustedDistance;
            }
        }

        // Smooth position — no jitter
        transform.position = Vector3.Lerp(transform.position, finalPosition, positionLerpSpeed * Time.deltaTime);
        transform.rotation = Quaternion.LookRotation(lookTarget - transform.position);
    }
}
