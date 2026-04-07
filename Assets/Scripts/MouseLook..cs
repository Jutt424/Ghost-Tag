using UnityEngine;

public class MouseLook : MonoBehaviour
{
    public Transform player;
    public float sensitivity = 180f;
    public Vector3 offset = new Vector3(0, 2f, -4f);
    public float rotationSmoothTime = 0.08f;
    public float lookHeight = 1.5f;

    private float xRotation = 20f;
    private float yRotation;
    private float currentYRotation;
    private float rotationVelocity;

    private void Awake()
    {
        if (player == null && Camera.main != null)
        {
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            if (controller != null)
            {
                player = controller.transform;
            }
        }

        currentYRotation = yRotation;
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        float inputX = 0f;

        if (Input.touchCount > 0)
        {
            // MOBILE (RIGHT SIDE ONLY)
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);

                if (touch.position.x > Screen.width / 2)
                {
                    if (touch.phase == TouchPhase.Moved)
                    {
                        inputX = touch.deltaPosition.x * 0.1f;
                    }
                    break;
                }
            }
        }
        else
        {
            // PC ONLY (no touches active)
            inputX = Input.GetAxis("Mouse X");
        }

        yRotation += inputX * sensitivity * Time.deltaTime;

        // Keep the camera at a stable mobile-style pitch and only rotate left/right.
        xRotation = 20f;
        currentYRotation = Mathf.SmoothDampAngle(
            currentYRotation,
            yRotation,
            ref rotationVelocity,
            rotationSmoothTime
        );

        Quaternion rotation = Quaternion.Euler(xRotation, currentYRotation, 0f);
        Vector3 lookTarget = player.position + Vector3.up * lookHeight;
        Vector3 finalPosition = player.position + rotation * offset;

        transform.position = finalPosition;
        transform.rotation = Quaternion.LookRotation(lookTarget - transform.position);
    }
}
