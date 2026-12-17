using UnityEngine;

// Shows a slowly spinning model on a pickup instead of the plain cube (goes on pickup prefabs).
public enum PickupShape
{
    None,       // use the Model prefab
    Shotgun,    // shape shotgun (no shotgun model in the pack)
    Medkit,
    AmmoBox
}

public class PickupModel : MonoBehaviour
{
    [Header("Model")]
    public GameObject model;                  // prefab to show (e.g. P_LPSP_WEP_AR_01)
    public PickupShape shape = PickupShape.None; // or build a simple shape instead
    public float modelSize = 1f;              // world scale of the model
    public bool hideCube = true;

    [Header("Motion")]
    public float spinSpeed = 45f;             // degrees per second
    public float floatHeight = 0.5f;          // how high above the pickup's position
    public float bobAmount = 0.08f;
    public float bobSpeed = 2f;

    [Header("Glow")]
    public bool addGlow = true;               // small light so it's visible in the dark
    public Color glowColor = new Color(1f, 0.85f, 0.6f);
    public float glowIntensity = 0.8f;

    [Header("Despawn Blink")]
    public float blinkDuration = 2f;          // starts blinking this long before it disappears

    private Transform pivot;
    private float bobOffset;
    private float despawnTime = -1f;
    private Renderer[] blinkRenderers;
    private Light[] blinkLights;

    void Start()
    {
        // when will this pickup disappear? (lifetime is on the pickup script)
        float lifetime = FindLifetime();

        if (lifetime > 0f)
            despawnTime = Time.time + lifetime;

        // pivot that spins, the model is centered on it
        pivot = new GameObject("ModelPivot").transform;
        pivot.SetParent(transform, false);

        GameObject visual = null;

        switch (shape)
        {
            case PickupShape.Shotgun:
                visual = WeaponViewModel.CreateShotgunPlaceholder(pivot);
                break;

            case PickupShape.Medkit:
                visual = CreateMedkit(pivot);
                break;

            case PickupShape.AmmoBox:
                visual = CreateAmmoBox(pivot);
                break;

            default:
                if (model != null)
                    visual = Instantiate(model, pivot);
                break;
        }

        if (visual == null)
            return;

        // undo the pickup's own scale so modelSize is the real size
        Vector3 parentScale = transform.lossyScale;
        pivot.localScale = new Vector3(
            modelSize / parentScale.x,
            modelSize / parentScale.y,
            modelSize / parentScale.z);

        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        // the pack's scripts/animations aren't in the project, just show the model
        foreach (Animator a in visual.GetComponentsInChildren<Animator>())
            a.enabled = false;

        foreach (Collider c in visual.GetComponentsInChildren<Collider>())
            Destroy(c);

        // center the model on the pivot so it spins in place
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();

        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;

            foreach (Renderer r in renderers)
                bounds.Encapsulate(r.bounds);

            visual.transform.position -= bounds.center - pivot.position;
        }

        // hide the cube but keep its trigger collider so it can still be picked up
        if (hideCube)
        {
            Renderer cube = GetComponent<Renderer>();

            if (cube != null)
                cube.enabled = false;
        }

        if (addGlow)
        {
            Light glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(pivot, false);
            glow.type = LightType.Point;
            glow.color = glowColor;
            glow.range = 1.5f;
            glow.intensity = glowIntensity;
            glow.shadows = LightShadows.None;
        }

        bobOffset = Random.value * 10f;
    }

    // white box with a red cross on both sides and a handle
    static GameObject CreateMedkit(Transform parent)
    {
        GameObject root = new GameObject("Medkit");
        root.transform.SetParent(parent, false);

        Color white = new Color(0.9f, 0.9f, 0.9f);
        Color red = new Color(0.85f, 0.1f, 0.1f);
        Color dark = new Color(0.2f, 0.2f, 0.2f);

        // case
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.26f, 0.12f), Vector3.zero, white);

        // red cross, front and back
        foreach (float z in new[] { -0.062f, 0.062f })
        {
            WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0f, z), new Vector3(0.18f, 0.06f, 0.005f), Vector3.zero, red);
            WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0f, z), new Vector3(0.06f, 0.18f, 0.005f), Vector3.zero, red);
        }

        // handle
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.14f, 0.025f, 0.04f), Vector3.zero, dark);
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(-0.06f, 0.14f, 0f), new Vector3(0.02f, 0.03f, 0.04f), Vector3.zero, dark);
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0.06f, 0.14f, 0f), new Vector3(0.02f, 0.03f, 0.04f), Vector3.zero, dark);

        RemoveColliders(root);
        return root;
    }

    // olive ammo crate with a lid and a few bullets on top
    static GameObject CreateAmmoBox(Transform parent)
    {
        GameObject root = new GameObject("AmmoBox");
        root.transform.SetParent(parent, false);

        Color olive = new Color(0.3f, 0.35f, 0.15f);
        Color darkOlive = new Color(0.2f, 0.23f, 0.1f);
        Color brass = new Color(0.85f, 0.65f, 0.2f);
        Color tip = new Color(0.6f, 0.35f, 0.2f);

        // box and lid
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.32f, 0.16f, 0.16f), Vector3.zero, olive);
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0.085f, 0f), new Vector3(0.33f, 0.02f, 0.17f), Vector3.zero, darkOlive);

        // latch
        WeaponViewModel.AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0.05f, -0.082f), new Vector3(0.05f, 0.04f, 0.01f), Vector3.zero, darkOlive);

        // bullets standing on the lid
        for (int i = 0; i < 3; i++)
        {
            float x = -0.06f + i * 0.06f;
            WeaponViewModel.AddPart(root, PrimitiveType.Cylinder, new Vector3(x, 0.13f, 0f), new Vector3(0.025f, 0.035f, 0.025f), Vector3.zero, brass);
            WeaponViewModel.AddPart(root, PrimitiveType.Sphere, new Vector3(x, 0.168f, 0f), new Vector3(0.024f, 0.03f, 0.024f), Vector3.zero, tip);
        }

        RemoveColliders(root);
        return root;
    }

    static void RemoveColliders(GameObject root)
    {
        foreach (Collider c in root.GetComponentsInChildren<Collider>())
            Destroy(c);
    }

    float FindLifetime()
    {
        HealthPickup health = GetComponent<HealthPickup>();
        if (health != null) return health.lifetime;

        AmmoPickup ammo = GetComponent<AmmoPickup>();
        if (ammo != null) return ammo.lifetime;

        WeaponPickup weapon = GetComponent<WeaponPickup>();
        if (weapon != null) return weapon.lifetime;

        return -1f;
    }

    void UpdateBlink()
    {
        if (despawnTime < 0f)
            return;

        float timeLeft = despawnTime - Time.time;

        if (timeLeft > blinkDuration)
            return;

        // grab everything visible except the hidden cube (model, glow, label)
        if (blinkRenderers == null)
        {
            Renderer cube = GetComponent<Renderer>();
            blinkRenderers = System.Array.FindAll(
                GetComponentsInChildren<Renderer>(), r => r != cube);
            blinkLights = GetComponentsInChildren<Light>();
        }

        // blink faster as it gets closer to disappearing (3 -> 8 blinks per second)
        float rate = Mathf.Lerp(8f, 3f, Mathf.Clamp01(timeLeft / blinkDuration));
        bool visible = Mathf.Repeat(Time.time * rate, 1f) < 0.6f;

        foreach (Renderer r in blinkRenderers)
            if (r != null) r.enabled = visible;

        foreach (Light l in blinkLights)
            if (l != null) l.enabled = visible;
    }

    void Update()
    {
        UpdateBlink();

        if (pivot == null)
            return;

        // spin around the world up axis
        pivot.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        // float up and down
        float bob = Mathf.Sin((Time.time + bobOffset) * bobSpeed) * bobAmount;
        pivot.position = transform.position + Vector3.up * (floatHeight + bob);
    }
}
