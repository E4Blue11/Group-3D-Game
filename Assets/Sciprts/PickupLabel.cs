using UnityEngine;
using TMPro;

// Shows a floating text label above a pickup (HEALTH, AMMO, SHOTGUN, etc.)
public class PickupLabel : MonoBehaviour
{
    [Header("Label")]
    public string labelText = "PICKUP";
    public Color labelColor = Color.white;
    public float height = 0.8f;      // how far above the pickup
    public float fontSize = 5f;

    private TextMeshPro label;
    private Camera cam;

    void Start()
    {
        cam = Camera.main;

        // child object so it gets destroyed along with the pickup
        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(transform, false);

        label = labelObject.AddComponent<TextMeshPro>();
        label.text = labelText;
        label.color = labelColor;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    void LateUpdate()
    {
        if (label == null)
            return;

        if (cam == null)
            cam = Camera.main;

        // stay above the pickup
        label.transform.position = transform.position + Vector3.up * height;

        // face the camera
        if (cam != null)
            label.transform.rotation = Quaternion.LookRotation(
                label.transform.position - cam.transform.position
            );
    }
}
