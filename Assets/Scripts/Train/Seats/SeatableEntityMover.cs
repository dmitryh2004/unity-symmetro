using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SeatableEntityMover : MonoBehaviour
{
    public EntityAttachmentZone CurrentZone { get; private set; }

    [Header("Input velocity in local space of zone")]
    public Vector3 inputVelocityLocal; // то, что ты задаёшь как "скорость игрока"
    public Vector3 lastLocalPosition;

    private Rigidbody rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void SetZone(EntityAttachmentZone zone)
    {
        CurrentZone = zone;
    }

    public void SaveLocalPosition()
    {
        lastLocalPosition = CurrentZone.transform.InverseTransformPoint(transform.position);
    }

    public void RestoreLocalPosition()
    {
        Vector3 newPosition = CurrentZone.transform.TransformPoint(lastLocalPosition);
        // transform.position = newPosition;
        if (rb != null) rb.position = newPosition;
    }

    private void FixedUpdate()
    {
        Vector3 targetVelocityWorld = inputVelocityLocal;

        if (CurrentZone != null)
        {
            targetVelocityWorld += CurrentZone.WorldVelocity;

            var omega = CurrentZone.WorldAngularVelocity; // в рад/с
            var r = transform.position - CurrentZone.transform.position;
            var rotationVelocity = Vector3.Cross(omega, r);

            targetVelocityWorld += rotationVelocity;

            transform.Rotate(-omega * Time.fixedDeltaTime);
            // transform.Rotate(transform.up, omega.magnitude * Mathf.Rad2Deg * Time.fixedDeltaTime);
        }
        else
        {

        }

        rb.linearVelocity = targetVelocityWorld;
        // Debug.Log($"inputVelocityLocal = {inputVelocityLocal}; current zone velocity = {CurrentZone.WorldVelocity}; result = {rb.linearVelocity}");
    }
}
