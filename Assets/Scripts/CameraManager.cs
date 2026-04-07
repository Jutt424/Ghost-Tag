using UnityEngine;

public class CameraManager : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Vector3 offset;
    [SerializeField] private float smoothTime = 0.2f;

    private Vector3 velocity = Vector3.zero;

    private void Awake()
    {
        if (TryGetComponent<MouseLook>(out MouseLook mouseLook) && mouseLook.enabled)
        {
            enabled = false;
            return;
        }

        transform.position = playerTransform.position + offset;
    }

    private void LateUpdate()
    {
        if (playerTransform == null)
        {
            return;
        }

        Vector3 targetPosition = playerTransform.position + offset;

        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref velocity,
            smoothTime
        );
    }
}
