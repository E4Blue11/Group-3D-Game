using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Blood splats on the floor and walls when zombies get shot.
// Use BloodSplats.Spawn(hitPoint, bulletDirection); it creates itself the first time.
public class BloodSplats : MonoBehaviour
{
    [Header("Splats")]
    public int maxSplats = 80;                   // oldest ones get removed after this
    public float splatLifetime = 45f;
    [Range(0f, 1f)] public float floorChance = 0.6f;
    public float wallDistance = 2.5f;            // blood only reaches walls this close behind the zombie
    public Vector2 floorSize = new Vector2(0.35f, 0.8f);
    public Vector2 wallSize = new Vector2(0.3f, 0.6f);

    private static BloodSplats instance;
    private Material[] materials;
    private readonly Queue<GameObject> splats = new Queue<GameObject>();

    public static void Spawn(Vector3 hitPoint, Vector3 direction)
    {
        if (instance == null)
            instance = new GameObject("BloodSplats").AddComponent<BloodSplats>();

        instance.SpawnSplats(hitPoint, direction);
    }

    void Awake()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        materials = new Material[3];

        for (int i = 0; i < materials.Length; i++)
        {
            Material m = new Material(lit);
            m.SetTexture("_BaseMap", MakeSplatTexture(i * 7919 + 13));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.6f);          // wet
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            materials[i] = m;
        }
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    void SpawnSplats(Vector3 hitPoint, Vector3 direction)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z).normalized;

        // floor, a little behind the zombie (blood sprays away from the shooter)
        if (Random.value < floorChance)
        {
            Vector3 start = hitPoint + flat * Random.Range(0.2f, 0.9f) + Random.insideUnitSphere * 0.2f;

            if (FirstNonZombieHit(new Ray(start, Vector3.down), 3f, out RaycastHit floorHit))
                Place(floorHit, Random.Range(floorSize.x, floorSize.y));
        }

        // wall right behind the zombie
        Vector3 wallDirection = (direction + Random.insideUnitSphere * 0.15f).normalized;

        if (FirstNonZombieHit(new Ray(hitPoint, wallDirection), wallDistance, out RaycastHit wallHit))
            Place(wallHit, Random.Range(wallSize.x, wallSize.y));
    }

    // first thing the ray hits that isn't a zombie (the ray starts on the zombie's body)
    bool FirstNonZombieHit(Ray ray, float distance, out RaycastHit result)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<ZombieHealth>() != null)
                continue;

            if (h.collider.GetComponentInParent<CharacterController>() != null)
                continue;   // not on the player

            result = h;
            return true;
        }

        result = default;
        return false;
    }

    void Place(RaycastHit hit, float size)
    {
        GameObject splat = GameObject.CreatePrimitive(PrimitiveType.Quad);
        splat.name = "BloodSplat";
        Destroy(splat.GetComponent<Collider>());

        // sit just above the surface, facing out of it, random spin
        splat.transform.position = hit.point + hit.normal * Random.Range(0.005f, 0.015f);
        splat.transform.rotation =
            Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        splat.transform.localScale = Vector3.one * size;

        MeshRenderer r = splat.GetComponent<MeshRenderer>();
        r.sharedMaterial = materials[Random.Range(0, materials.Length)];
        r.shadowCastingMode = ShadowCastingMode.Off;

        Destroy(splat, splatLifetime);
        splats.Enqueue(splat);

        // limit how many there are at once
        while (splats.Count > maxSplats)
        {
            GameObject oldest = splats.Dequeue();

            if (oldest != null)
                Destroy(oldest);
        }
    }

    // dark red blob with a ragged edge and a few droplets around it
    Texture2D MakeSplatTexture(int seed)
    {
        const int size = 128;
        Random.State saved = Random.state;
        Random.InitState(seed);

        // ragged edge: radius changes with the angle
        float[] waves = new float[6];
        float[] phases = new float[6];

        for (int i = 0; i < waves.Length; i++)
        {
            waves[i] = Random.Range(0.02f, 0.06f);
            phases[i] = Random.Range(0f, Mathf.PI * 2f);
        }

        int dropletCount = Random.Range(6, 12);
        Vector3[] droplets = new Vector3[dropletCount];   // x, y, radius

        for (int i = 0; i < dropletCount; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(0.38f, 0.85f);
            droplets[i] = new Vector3(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance, Random.Range(0.025f, 0.07f));
        }

        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / size * 2f - 1f;
                float py = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(px * px + py * py);
                float angle = Mathf.Atan2(py, px);

                float radius = 0.33f;

                for (int i = 0; i < waves.Length; i++)
                    radius += waves[i] * Mathf.Sin(angle * (i + 2) + phases[i]);

                float alpha = distance < radius ? 1f : 0f;

                foreach (Vector3 d in droplets)
                {
                    float dx = px - d.x;
                    float dy = py - d.y;

                    if (dx * dx + dy * dy < d.z * d.z)
                        alpha = 1f;
                }

                // darker in the middle, slightly lighter at the edge
                float shade = Mathf.Lerp(0.28f, 0.42f, Mathf.Clamp01(distance / 0.5f));
                pixels[y * size + x] = new Color(shade, 0.02f, 0.02f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        Random.state = saved;
        return texture;
    }
}
