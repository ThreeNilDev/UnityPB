using UnityEngine;

public class PlayerLook : MonoBehaviour
{
    [SerializeField]
    private Transform cameraPivot;

    [SerializeField]
    private float minPitch = -80f;

    [SerializeField]
    private float maxPitch = 80f;

    [SerializeField]
    private Vector3 baseCameraOffset = new Vector3(0f, 0.6f, 0f);

    [SerializeField]
    private float offsetLerpSpeed = 8f;

    private float pitch;
    public float Pitch => pitch;
    private Vector3 targetOffset;

    [SerializeField]
    private float defaultYawRange = 180f;

    private Vector3 yawReference;
    private float yawRange = 180f;
    private bool yawClamped;


    public void SetYawClamp(Vector3 worldReference, float range)
    {
        yawReference = worldReference;
        yawReference.y = 0f;
        yawReference.Normalize();
        yawRange = range;
        yawClamped = true;
    }

    public void ClearYawClamp() => yawClamped = false;

    private void Awake()
    {
        targetOffset = Vector3.zero;
        cameraPivot.localPosition = baseCameraOffset;
    }

    public void AddLook(Vector2 delta)
    {
        transform.Rotate(0f, delta.x, 0f);

        pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        
        if (yawClamped)
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;

            float offset = Vector3.SignedAngle(yawReference, forward, Vector3.up);
            //Debug.Log($"offset {offset:F0}, range {yawRange}");
            if (Mathf.Abs(offset) > yawRange)
            {
                float clamped = Mathf.Sign(offset) * yawRange;
                transform.rotation = Quaternion.Euler(
                    0f,
                    Quaternion.LookRotation(yawReference).eulerAngles.y + clamped,
                    0f
                );
            }
        }
    }

    public void SetCameraOffset(Vector3 offset) => targetOffset = offset;

    public void ResetCameraOffset() => targetOffset = Vector3.zero;

    private void LateUpdate()
    {
        Vector3 desired = baseCameraOffset + targetOffset;
        cameraPivot.localPosition = Vector3.Lerp(
            cameraPivot.localPosition,
            desired,
            offsetLerpSpeed * Time.deltaTime
        );
    }

    public void SetBaseHeight(float y) =>
        baseCameraOffset = new Vector3(baseCameraOffset.x, y, baseCameraOffset.z);
}
