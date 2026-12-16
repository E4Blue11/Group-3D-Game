using UnityEngine;
using UnityEngine.Rendering;

// Shows the current gun in front of the camera (goes on the player's camera).
// PlayerShooting adds this automatically if it's missing and calls Show() / Kick().
public class WeaponViewModel : MonoBehaviour
{
    const string PackPath =
        "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Prefabs/Weapons/";

    [Header("Models")]
    public GameObject pistolModel;      // P_LPSP_WEP_Handgun_03
    public GameObject rifleModel;       // P_LPSP_WEP_AR_01
    // no shotgun model in the pack, so a simple placeholder is built from shapes

    [Header("Position in front of the camera")]
    public Vector3 pistolPosition = new Vector3(0.16f, -0.2f, 0.35f);
    public Vector3 riflePosition = new Vector3(0.15f, -0.22f, 0.3f);
    public Vector3 shotgunPosition = new Vector3(0.15f, -0.22f, 0.35f);

    [Header("Recoil")]
    public float pistolKick = 0.04f;
    public float rifleKick = 0.025f;
    public float shotgunKick = 0.08f;
    public float kickReturnSpeed = 12f;

    [Header("Walk Bob")]
    public float bobSideAmount = 0.012f;     // left/right sway in meters
    public float bobUpAmount = 0.008f;       // up/down bounce in meters
    public float bobTilt = 1.5f;             // degrees of roll while swaying
    public float bobCyclesPerMeter = 0.25f;  // one left-right cycle every 4 m (a bounce every step)
    public float fullBobSpeed = 4f;          // speed (m/s) where the bob is at full strength
    public float idleBreathAmount = 0.002f;  // tiny movement when standing still

    [Header("Camera")]
    public float nearClipPlane = 0.03f;     // so the gun doesn't get cut off

    [Header("Lighting")]
    public bool addGunLight = true;         // dim light so the gun is visible in the dark arena
    public float gunLightIntensity = 0.6f;

    private GameObject pistolInstance;
    private GameObject rifleInstance;
    private GameObject shotgunInstance;
    private GameObject current;
    private Vector3 currentBasePosition;
    private float currentKickAmount;
    private float kick;                     // 0 = resting, 1 = full kick
    private CharacterController playerController;
    private float bobPhase;
    private float bobBlend;                 // 0 = standing still, 1 = walking

#if UNITY_EDITOR
    // fills in the models when the component is added in the editor
    void Reset()
    {
        LoadDefaultModels();
    }

    void LoadDefaultModels()
    {
        if (pistolModel == null)
            pistolModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                PackPath + "P_LPSP_WEP_Handgun_03.prefab");

        if (rifleModel == null)
            rifleModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                PackPath + "P_LPSP_WEP_AR_01.prefab");
    }
#endif

    void Awake()
    {
        playerController = GetComponentInParent<CharacterController>();
#if UNITY_EDITOR
        LoadDefaultModels();
#endif
        Camera cam = GetComponent<Camera>();

        if (cam != null && cam.nearClipPlane > nearClipPlane)
            cam.nearClipPlane = nearClipPlane;

        pistolInstance = SpawnModel(pistolModel, pistolPosition);
        rifleInstance = SpawnModel(rifleModel, riflePosition);
        shotgunInstance = BuildShotgunPlaceholder(shotgunPosition);

        if (addGunLight)
        {
            Light gunLight = new GameObject("GunLight").AddComponent<Light>();
            gunLight.transform.SetParent(transform, false);
            gunLight.transform.localPosition = new Vector3(0.1f, 0f, 0.1f);
            gunLight.type = LightType.Point;
            gunLight.range = 0.8f;
            gunLight.intensity = gunLightIntensity;
            gunLight.shadows = LightShadows.None;
        }

        if (pistolModel == null || rifleModel == null)
            Debug.LogWarning("WeaponViewModel: gun models not assigned. Select the camera and drag the prefabs into Pistol Model / Rifle Model.");
    }

    GameObject SpawnModel(GameObject prefab, Vector3 position)
    {
        if (prefab == null)
            return null;

        GameObject model = Instantiate(prefab, transform);
        model.name = prefab.name + " (view)";
        model.transform.localPosition = position;
        model.transform.localRotation = Quaternion.identity;

        // the pack's own animation/controller scripts aren't in the project, so just show the model
        foreach (Animator a in model.GetComponentsInChildren<Animator>())
            a.enabled = false;

        PrepareForViewModel(model);
        model.SetActive(false);
        return model;
    }

    GameObject BuildShotgunPlaceholder(Vector3 position)
    {
        GameObject root = CreateShotgunPlaceholder(transform);
        root.name = "Shotgun (placeholder view)";
        root.transform.localPosition = position;

        PrepareForViewModel(root);
        root.SetActive(false);
        return root;
    }

    // simple shotgun made from shapes (the pack has no shotgun model), also used by pickups
    public static GameObject CreateShotgunPlaceholder(Transform parent)
    {
        GameObject root = new GameObject("Shotgun (placeholder)");
        root.transform.SetParent(parent, false);

        Color metal = new Color(0.15f, 0.15f, 0.16f);
        Color wood = new Color(0.35f, 0.2f, 0.1f);

        // two barrels
        AddPart(root, PrimitiveType.Cylinder, new Vector3(-0.018f, 0.02f, 0.25f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(90f, 0f, 0f), metal);
        AddPart(root, PrimitiveType.Cylinder, new Vector3(0.018f, 0.02f, 0.25f), new Vector3(0.035f, 0.22f, 0.035f), new Vector3(90f, 0f, 0f), metal);
        // body
        AddPart(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.02f), new Vector3(0.07f, 0.08f, 0.14f), Vector3.zero, metal);
        // pump
        AddPart(root, PrimitiveType.Cube, new Vector3(0f, -0.025f, 0.22f), new Vector3(0.06f, 0.045f, 0.14f), Vector3.zero, wood);
        // grip / stock
        AddPart(root, PrimitiveType.Cube, new Vector3(0f, -0.06f, -0.08f), new Vector3(0.05f, 0.12f, 0.06f), new Vector3(-20f, 0f, 0f), wood);

        // no colliders on the shapes
        foreach (Collider c in root.GetComponentsInChildren<Collider>())
            Destroy(c);

        return root;
    }

    public static void AddPart(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = pos;
        part.transform.localScale = scale;
        part.transform.localEulerAngles = euler;

        Renderer r = part.GetComponent<Renderer>();
        if (r.material.HasProperty("_BaseColor"))
            r.material.SetColor("_BaseColor", color);
        else
            r.material.color = color;
    }

    void PrepareForViewModel(GameObject model)
    {
        // no colliders, so bullets and the flashlight check don't hit the gun
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            Destroy(c);

        // no shadows, so the flashlight doesn't throw a giant gun shadow on the floor
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    // called by PlayerShooting when a weapon is equipped
    public void Show(WeaponType weapon)
    {
        if (pistolInstance != null) pistolInstance.SetActive(false);
        if (rifleInstance != null) rifleInstance.SetActive(false);
        if (shotgunInstance != null) shotgunInstance.SetActive(false);

        switch (weapon)
        {
            case WeaponType.Pistol:
                current = pistolInstance;
                currentBasePosition = pistolPosition;
                currentKickAmount = pistolKick;
                break;

            case WeaponType.AssaultRifle:
                current = rifleInstance;
                currentBasePosition = riflePosition;
                currentKickAmount = rifleKick;
                break;

            case WeaponType.Shotgun:
                current = shotgunInstance;
                currentBasePosition = shotgunPosition;
                currentKickAmount = shotgunKick;
                break;
        }

        kick = 0f;

        if (current != null)
        {
            current.SetActive(true);
            current.transform.localPosition = currentBasePosition;
            current.transform.localRotation = Quaternion.identity;
        }
    }

    // moves the muzzle flash to the end of the current gun's barrel
    public void MoveMuzzlePoint(Transform muzzlePoint)
    {
        if (current == null || muzzlePoint == null)
            return;

        Transform socket = FindChild(current.transform, "SOCKET_Muzzle");

        Vector3 worldPos = socket != null
            ? socket.position
            : current.transform.TransformPoint(new Vector3(0f, 0.02f, 0.37f)); // shotgun barrel end

        muzzlePoint.position = worldPos;
    }

    // called by PlayerShooting every shot
    public void Kick()
    {
        kick = 1f;
    }

    void LateUpdate()
    {
        if (current == null)
            return;

        kick = Mathf.MoveTowards(kick, 0f, kickReturnSpeed * Time.deltaTime);

        // walking bob, based on how fast the player is moving on the ground
        float speed = 0f;

        if (playerController != null && playerController.isGrounded)
        {
            Vector3 velocity = playerController.velocity;
            velocity.y = 0f;
            speed = velocity.magnitude;
        }

        bobPhase += speed * bobCyclesPerMeter * 2f * Mathf.PI * Time.deltaTime;

        float targetBlend = Mathf.Clamp01(speed / fullBobSpeed);
        bobBlend = Mathf.Lerp(bobBlend, targetBlend, 10f * Time.deltaTime);

        // figure-8: one sway left/right per cycle, a bounce on every step
        Vector3 bob = new Vector3(
            Mathf.Sin(bobPhase) * bobSideAmount,
            -Mathf.Abs(Mathf.Cos(bobPhase)) * bobUpAmount,
            0f) * bobBlend;

        // slow breathing when standing still
        bob.y += Mathf.Sin(Time.time * 1.6f) * idleBreathAmount * (1f - bobBlend);

        float roll = Mathf.Sin(bobPhase) * bobTilt * bobBlend;

        // push back and tilt up when shooting, then settle
        current.transform.localPosition =
            currentBasePosition + bob + new Vector3(0f, 0f, -currentKickAmount * kick);

        current.transform.localRotation =
            Quaternion.Euler(-currentKickAmount * 100f * kick, 0f, roll);
    }

    static Transform FindChild(Transform parent, string childName)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == childName)
                return t;
        }

        return null;
    }
}
