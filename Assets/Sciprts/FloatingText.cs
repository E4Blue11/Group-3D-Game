using UnityEngine;
using TMPro;

// "+100" style text that floats up, faces the camera and fades out.
// Use FloatingText.Spawn(...) from anywhere.
public class FloatingText : MonoBehaviour
{
    public float lifetime = 1.2f;
    public float riseSpeed = 0.9f;

    private TextMeshPro text;
    private Camera cam;
    private float age;
    private Color baseColor;

    public static void Spawn(string message, Vector3 position, Color color, float fontSize)
    {
        GameObject go = new GameObject("FloatingText");
        go.transform.position = position;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = message;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.fontStyle = FontStyles.Bold;

        FloatingText floating = go.AddComponent<FloatingText>();
        floating.text = tmp;
        floating.baseColor = color;
    }

    void Start()
    {
        cam = Camera.main;

        // small random sideways drift so several popups don't stack exactly
        transform.position += new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f));
    }

    void LateUpdate()
    {
        age += Time.deltaTime;

        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float t = age / lifetime;

        // rise, slowing down
        transform.position += Vector3.up * riseSpeed * (1f - t) * Time.deltaTime;

        // pop in a little bigger, then settle
        float pop = 1f + 0.4f * Mathf.Clamp01(1f - age / 0.15f);
        transform.localScale = Vector3.one * pop;

        // fade out in the last 40%
        Color c = baseColor;
        c.a = Mathf.Clamp01((1f - t) / 0.4f);
        text.color = c;

        if (cam == null)
            cam = Camera.main;

        if (cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
