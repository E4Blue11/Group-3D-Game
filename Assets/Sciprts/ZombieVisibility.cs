using UnityEngine;

public class ZombieVisibility : MonoBehaviour
{
    [Header("Flashlight")]
    public Transform flashlight;
    public float visibilityRange = 15f;
    public float visibilityAngle = 55f;
    public float closeRange = 3f;              // zombies this close are always visible

    private Renderer[] zombieRenderers;

    void Start()
    {
        // Find the player's flashlight
        if (flashlight == null)
        {
            GameObject lightObject = GameObject.Find("Flashlight");

            if (lightObject != null)
                flashlight = lightObject.transform;
        }

        zombieRenderers = GetComponentsInChildren<Renderer>();

        SetVisible(false);
    }

    void LateUpdate()
    {
        if (flashlight == null)
            return;

        // check feet, chest and head so close zombies dont get missed
        bool inFlashlight =
            IsLit(transform.position + Vector3.up * 0.2f) ||
            IsLit(transform.position + Vector3.up * 1f) ||
            IsLit(transform.position + Vector3.up * 1.7f);

        // always show zombies that are right next to the player
        Vector3 flat = transform.position - flashlight.position;
        flat.y = 0f;

        if (flat.magnitude <= closeRange)
            inFlashlight = true;

        SetVisible(inFlashlight);
    }

    bool IsLit(Vector3 point)
    {
        Vector3 direction = point - flashlight.position;
        float distance = direction.magnitude;

        float angle = Vector3.Angle(
            flashlight.forward,
            direction
        );

        if (distance > visibilityRange || angle > visibilityAngle / 2f)
            return false;

        // Check if walls block the flashlight
        if (Physics.Raycast(
            flashlight.position,
            direction.normalized,
            out RaycastHit hit,
            distance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            return hit.collider.GetComponentInParent<ZombieVisibility>() == this;
        }

        return true;
    }

    void SetVisible(bool visible)
    {
        // Hide or show the zombie model
        foreach (Renderer zombieRenderer in zombieRenderers)
        {
            if (zombieRenderer != null)
                zombieRenderer.enabled = visible;
        }
    }
}
