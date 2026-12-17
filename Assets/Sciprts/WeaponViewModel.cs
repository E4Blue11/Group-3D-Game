using UnityEngine;
using UnityEngine.Rendering;

// Shows the current gun in front of the camera (goes on the player's camera).
// PlayerShooting adds this automatically if it's missing and calls Show() / Kick() / PlayReload().
// Also handles: walk bob, recoil, reload and switch animations, and ejected shell casings.
public class WeaponViewModel : MonoBehaviour
{
    const string PackPath =
        "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Prefabs/Weapons/";
    const string PackRoot =
        "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/";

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

    [Header("Reload / Switch Animation")]
    public float reloadDip = 0.08f;          // how far the gun drops while reloading
    public float reloadTiltDown = 25f;       // degrees
    public float reloadRoll = 30f;           // degrees, turns the gun on its side
    public float switchDuration = 0.3f;      // time to raise a new gun
    public float switchDrop = 0.25f;         // how far below it starts

    [Header("Shell Casings")]
    public bool ejectCasings = true;
    public GameObject smallCasing;           // P_LPSP_Casing_Small (pistol)
    public GameObject bigCasing;             // P_LPSP_Casing_Big (rifle)
    public AudioClip[] casingSounds;         // clinks when a casing hits the ground
    public float casingVolume = 0.25f;
    public float casingLifetime = 4f;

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
    private WeaponType currentType;
    private float reloadTimer;
    private float reloadDuration;
    private float switchTimer;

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

        if (smallCasing == null)
            smallCasing = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                PackRoot + "Prefabs/Casings/P_LPSP_Casing_Small.prefab");

        if (bigCasing == null)
            bigCasing = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                PackRoot + "Prefabs/Casings/P_LPSP_Casing_Big.prefab");

        if (casingSounds == null || casingSounds.Length == 0)
        {
            casingSounds = new AudioClip[5];

            for (int i = 0; i < 5; i++)
            {
                casingSounds[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                    PackRoot + "Audio/SFX/Debris/S_Debris_Metal_0" + (i + 1) + ".wav");
            }
        }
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
            default:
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
        currentType = weapon;
        reloadTimer = 0f;                    // switching cancels the reload animation
        switchTimer = switchDuration;        // raise the new gun from below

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

        if (ejectCasings)
            EjectCasing();
    }

    // called by PlayerShooting when a reload starts
    public void PlayReload(float duration)
    {
        reloadDuration = Mathf.Max(duration, 0.1f);
        reloadTimer = reloadDuration;
    }

    void EjectCasing()
    {
        if (current == null)
            return;

        GameObject casing;

        if (currentType == WeaponType.Shotgun)
            casing = CreateShotgunShell();
        else
            casing = CreateCasingFromPrefab(currentType == WeaponType.AssaultRifle ? bigCasing : smallCasing);

        if (casing == null)
            return;

        // spawn at the gun's ejection port (or the right side of the shotgun)
        Transform port = FindChild(current.transform, "SOCKET_Eject");

        casing.transform.position = port != null
            ? port.position
            : current.transform.TransformPoint(new Vector3(0.04f, 0.02f, 0.05f));

        casing.transform.rotation = Random.rotation;
        casing.layer = 2;                     // Ignore Raycast, so bullets and the flashlight check skip it

        Rigidbody body = casing.AddComponent<Rigidbody>();
        body.mass = 0.02f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // fly out to the right and up, keeping the player's own movement
        Vector3 velocity =
            transform.right * Random.Range(1.2f, 2f) +
            transform.up * Random.Range(1f, 1.8f) -
            transform.forward * 0.3f;

        if (playerController != null)
            velocity += playerController.velocity;

        body.linearVelocity = velocity;
        body.angularVelocity = Random.insideUnitSphere * 20f;

        // don't bump into the player
        Collider casingCollider = casing.GetComponent<Collider>();

        if (casingCollider != null && playerController != null)
            Physics.IgnoreCollision(casingCollider, playerController);

        ShellCasing shell = casing.AddComponent<ShellCasing>();
        shell.sounds = casingSounds;
        shell.volume = casingVolume;
        shell.lifetime = casingLifetime;
    }

    // copies the casing mesh from the pack (without its missing scripts)
    GameObject CreateCasingFromPrefab(GameObject prefab)
    {
        if (prefab == null)
            return null;

        MeshFilter meshFilter = prefab.GetComponentInChildren<MeshFilter>();
        MeshRenderer meshRenderer = prefab.GetComponentInChildren<MeshRenderer>();

        if (meshFilter == null || meshRenderer == null)
            return null;

        GameObject casing = new GameObject("Casing");
        casing.transform.localScale = prefab.transform.localScale;
        casing.AddComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;

        MeshRenderer r = casing.AddComponent<MeshRenderer>();
        r.sharedMaterials = meshRenderer.sharedMaterials;
        r.shadowCastingMode = ShadowCastingMode.Off;

        casing.AddComponent<BoxCollider>();   // sizes itself to the mesh
        return casing;
    }

    // red shotgun shell with a brass end
    GameObject CreateShotgunShell()
    {
        GameObject shell = new GameObject("ShotgunShell");

        AddPart(shell, PrimitiveType.Cylinder, new Vector3(0f, 0.008f, 0f), new Vector3(0.022f, 0.022f, 0.022f), Vector3.zero, new Color(0.7f, 0.08f, 0.06f));
        AddPart(shell, PrimitiveType.Cylinder, new Vector3(0f, -0.022f, 0f), new Vector3(0.023f, 0.009f, 0.023f), Vector3.zero, new Color(0.85f, 0.65f, 0.2f));

        foreach (Collider c in shell.GetComponentsInChildren<Collider>())
            Destroy(c);

        foreach (Renderer r in shell.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider box = shell.AddComponent<BoxCollider>();
        box.size = new Vector3(0.022f, 0.064f, 0.022f);
        return shell;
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

        // reload: dip down, tilt and turn on its side, then come back (smooth in and out)
        float reloadAmount = 0f;

        if (reloadTimer > 0f)
        {
            reloadTimer -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(reloadTimer / reloadDuration);
            reloadAmount = Mathf.Sin(t * Mathf.PI);
            reloadAmount = reloadAmount * reloadAmount * (3f - 2f * reloadAmount);
        }

        // switch: new gun rises from below and levels out
        float switchAmount = 0f;

        if (switchTimer > 0f)
        {
            switchTimer -= Time.deltaTime;
            float t = Mathf.Clamp01(switchTimer / switchDuration);
            switchAmount = t * t;
        }

        Vector3 offset =
            bob +
            new Vector3(0f, 0f, -currentKickAmount * kick) +
            new Vector3(0f, -reloadDip * reloadAmount, 0f) +
            new Vector3(0f, -switchDrop * switchAmount, 0f);

        float pitch =
            -currentKickAmount * 100f * kick +
            reloadTiltDown * reloadAmount +
            40f * switchAmount;

        current.transform.localPosition = currentBasePosition + offset;
        current.transform.localRotation =
            Quaternion.Euler(pitch, 0f, roll + reloadRoll * reloadAmount);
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
