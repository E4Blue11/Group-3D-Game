using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public enum WeaponType
{
    Pistol,
    AssaultRifle,
    Shotgun
}

public class PlayerShooting : MonoBehaviour
{
    [Header("Weapon")]
    public Camera playerCamera;

    private WeaponType currentWeapon;
    private int damage;
    private float range;
    private float fireRate;

    [Header("Ammo")]
    private int magazineSize;
    private int currentAmmo;
    private int reserveAmmo;
    private int maxReserveAmmo;
    private float reloadTime;

    [Header("UI")]
    public TMP_Text ammoText;
    public TMP_Text weaponText;

    [Header("Muzzle Flash")]
    public Transform muzzlePoint;               // empty object at the end of the gun
    public ParticleSystem muzzleFlashParticles;
    public Light muzzleLight;
    public float muzzleLightDuration = 0.05f;

    [Header("Impact Effects")]
    public GameObject bloodImpactPrefab;        // when we hit a zombie
    public GameObject wallImpactPrefab;         // when we hit a wall or something else
    public float impactLifetime = 1.5f;

    [Header("Bullet Tracer")]
    public LineRenderer tracer;
    public float tracerDuration = 0.03f;
    public Color tracerColor = new Color(0.75f, 0.75f, 0.75f, 0.35f);   // used if no tracer is assigned

    [Header("Sounds")]
    public AudioSource audioSource;
    public AudioClip pistolShotSound;
    public AudioClip rifleShotSound;
    public AudioClip shotgunShotSound;
    public AudioClip reloadSound;
    [Range(0f, 0.3f)] public float pitchVariation = 0.08f;

    [Header("Camera Kick")]
    public float kickAmount = 0.04f;
    public float kickRecoverySpeed = 12f;

    [Header("Hit Marker")]
    public Image hitMarker;                    
    public float hitMarkerDuration = 0.1f;

    [Header("Headshots")]
    public float headshotMultiplier = 2f;
    [Range(0f, 1f)] public float headshotHeight = 0.72f;   // top 28% of the zombie's hitbox counts as the head
    public Color headshotMarkerColor = new Color(1f, 0.85f, 0.2f);

    [Header("Shotgun")]
    public int shotgunPellets = 6;
    public float shotgunSpread = 10f;          // max angle (degrees) a pellet can go off center

    private float muzzleLightTimer;
    private float tracerTimer;
    private float hitMarkerTimer;
    private Color hitMarkerColor;
    private Vector3 cameraStartLocalPos;
    private Vector3 cameraKickOffset;

    private float nextFireTime;
    private bool isReloading;
    private float reloadTimer;
    private WeaponViewModel viewModel;

    void Start()
    {
        // find the player camera
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (playerCamera != null)
            cameraStartLocalPos = playerCamera.transform.localPosition;

        // turn off effects at start
        if (muzzleLight != null)
            muzzleLight.enabled = false;

        // no tracer set up in the scene, so make a thin, semi-transparent grey one
        if (tracer == null)
            tracer = CreateDefaultTracer();

        if (tracer != null)
            tracer.enabled = false;

        if (hitMarker != null)
        {
            // the hit marker had no image, so it showed as a solid square; draw an X instead
            if (hitMarker.sprite == null)
            {
                hitMarker.sprite = MakeHitMarkerSprite();
                hitMarker.rectTransform.sizeDelta = new Vector2(32f, 32f);
            }

            hitMarkerColor = hitMarker.color;
            hitMarker.enabled = false;
        }

        // footstep sounds (added automatically if they're not on the player)
        if (GetComponent<PlayerFootsteps>() == null)
            gameObject.AddComponent<PlayerFootsteps>();

        // gun model in front of the camera (added automatically if it's not on the camera)
        if (playerCamera != null)
        {
            viewModel = playerCamera.GetComponentInChildren<WeaponViewModel>();

            if (viewModel == null)
                viewModel = playerCamera.gameObject.AddComponent<WeaponViewModel>();
        }

        EquipWeapon(WeaponType.Pistol);
    }

    void Update()
    {
        UpdateEffectTimers();

        if (Keyboard.current == null || Mouse.current == null)
            return;

        // switch to pistol when out of ammo
        if (currentWeapon != WeaponType.Pistol &&
            currentAmmo <= 0 &&
            reserveAmmo <= 0)
        {
            EquipWeapon(WeaponType.Pistol);
        }

        // update reload timer
        if (isReloading)
        {
            reloadTimer -= Time.deltaTime;

            if (reloadTimer <= 0f)
                FinishReload();

            return;
        }

        // reload with R
        if (Keyboard.current.rKey.wasPressedThisFrame)
            Reload();

        // automatically reload an empty magazine
        if (currentAmmo <= 0)
        {
            Reload();
            return;
        }

        // shoot with left click
        if (Mouse.current.leftButton.isPressed &&
            Time.time >= nextFireTime &&
            Cursor.lockState == CursorLockMode.Locked)
        {
            Shoot();
        }
    }

    void LateUpdate()
    {
        // camera recoil, using position bc PlayerMovement already changes the rotation
        if (playerCamera == null)
            return;

        cameraKickOffset = Vector3.Lerp(
            cameraKickOffset,
            Vector3.zero,
            kickRecoverySpeed * Time.deltaTime
        );

        playerCamera.transform.localPosition =
            cameraStartLocalPos + cameraKickOffset;
    }

    void Shoot()
    {
        currentAmmo--;
        nextFireTime = Time.time + fireRate;
        UpdateAmmoUI();

        PlayShootEffects();

        if (viewModel != null)
            viewModel.Kick();

        // shoot from the center of the camera
        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        // 0 = miss, 1 = hit, 2 = headshot
        int bestHit = 0;

        if (currentWeapon == WeaponType.Shotgun)
        {
            // shotgun fires several pellets in a cone, each one can hit a different zombie
            for (int i = 0; i < shotgunPellets; i++)
                bestHit = Mathf.Max(bestHit, FireBullet(GetSpreadRay(ray, shotgunSpread), i == 0));
        }
        else
        {
            bestHit = FireBullet(ray, true);
        }

        if (bestHit > 0)
            ShowHitMarker(bestHit == 2);
    }

    // fires one bullet (or pellet): returns 0 = miss, 1 = hit a zombie, 2 = headshot
    int FireBullet(Ray ray, bool useMainTracer)
    {
        // where the tracer ends if we miss
        Vector3 endPoint = ray.origin + ray.direction * range;
        int result = 0;

        // check if the bullet hits something
        // ignore trigger colliders (pickups) so they don't eat bullets
        if (Physics.Raycast(ray, out RaycastHit hit, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            endPoint = hit.point;

            ZombieHealth zombie =
                hit.collider.GetComponentInParent<ZombieHealth>();

            if (zombie != null)
            {
                // make the zombie flash red (before damage in case it dies)
                ZombieHitFlash flash =
                    zombie.GetComponent<ZombieHitFlash>();

                if (flash != null)
                    flash.Flash();

                SpawnImpact(bloodImpactPrefab, hit);
                BloodSplats.Spawn(hit.point, ray.direction);

                // head = the top part of the zombie's hitbox
                Bounds box = hit.collider.bounds;
                bool headshot = hit.point.y >= box.min.y + box.size.y * headshotHeight;

                int finalDamage = headshot
                    ? Mathf.RoundToInt(damage * headshotMultiplier)
                    : damage;

                result = headshot ? 2 : 1;
                zombie.TakeDamage(finalDamage, headshot);
            }
            else
            {
                SpawnImpact(wallImpactPrefab, hit);
            }
        }

        if (useMainTracer)
            ShowTracer(endPoint);
        else
            ShowExtraTracer(endPoint);

        return result;
    }

    // random direction inside a cone around the center ray
    Ray GetSpreadRay(Ray centerRay, float maxAngle)
    {
        Vector2 offset =
            Random.insideUnitCircle * Mathf.Tan(maxAngle * Mathf.Deg2Rad);

        Transform cam = playerCamera.transform;

        Vector3 direction =
            centerRay.direction +
            cam.right * offset.x +
            cam.up * offset.y;

        return new Ray(centerRay.origin, direction.normalized);
    }

    void PlayShootEffects()
    {
        // muzzle flash
        if (muzzleFlashParticles != null)
            muzzleFlashParticles.Play();

        // light flash for a short time
        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleLightTimer = muzzleLightDuration;
        }

        // play the right gun sound
        AudioClip clip = pistolShotSound;

        if (currentWeapon == WeaponType.AssaultRifle)
            clip = rifleShotSound;
        else if (currentWeapon == WeaponType.Shotgun)
            clip = shotgunShotSound;

        PlaySound(clip);

        // recoil (shotgun kicks more)
        float kick = kickAmount;

        if (currentWeapon == WeaponType.Shotgun)
            kick *= 2.5f;

        cameraKickOffset += new Vector3(
            Random.Range(-kick, kick) * 0.3f,
            Random.Range(0f, kick) * 0.3f,
            -kick
        );
    }

    void SpawnImpact(GameObject prefab, RaycastHit hit)
    {
        if (prefab == null)
            return;

        // spawn the effect facing out of the surface
        GameObject impact = Instantiate(
            prefab,
            hit.point + hit.normal * 0.01f,
            Quaternion.LookRotation(hit.normal)
        );

        // blood follows the zombie
        if (hit.collider.GetComponentInParent<ZombieHealth>() != null)
            impact.transform.SetParent(hit.collider.transform);

        Destroy(impact, impactLifetime);
    }

    LineRenderer CreateDefaultTracer()
    {
        LineRenderer line = new GameObject("BulletTracer").AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.material = new Material(Shader.Find("Sprites/Default"));   // simple see-through shader
        line.startWidth = 0.012f;
        line.endWidth = 0.006f;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        // faint at the gun, strongest just ahead, thinning out toward the target
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(tracerColor, 0f), new GradientColorKey(tracerColor, 1f) },
            new[]
            {
                new GradientAlphaKey(tracerColor.a * 0.4f, 0f),
                new GradientAlphaKey(tracerColor.a, 0.3f),
                new GradientAlphaKey(tracerColor.a * 0.6f, 1f)
            });
        line.colorGradient = gradient;

        // long enough to actually see
        if (tracerDuration < 0.05f)
            tracerDuration = 0.05f;

        return line;
    }

    void ShowTracer(Vector3 endPoint)
    {
        if (tracer == null)
            return;

        Vector3 start = muzzlePoint != null
            ? muzzlePoint.position
            : playerCamera.transform.position;

        tracer.positionCount = 2;
        tracer.SetPosition(0, start);
        tracer.SetPosition(1, endPoint);
        tracer.enabled = true;
        tracerTimer = tracerDuration;
    }

    // extra tracer lines for the other shotgun pellets (copies the main tracer's look)
    void ShowExtraTracer(Vector3 endPoint)
    {
        if (tracer == null)
            return;

        Vector3 start = muzzlePoint != null
            ? muzzlePoint.position
            : playerCamera.transform.position;

        LineRenderer line =
            new GameObject("PelletTracer").AddComponent<LineRenderer>();

        line.sharedMaterial = tracer.sharedMaterial;
        line.widthCurve = tracer.widthCurve;
        line.widthMultiplier = tracer.widthMultiplier;
        line.colorGradient = tracer.colorGradient;
        line.numCapVertices = tracer.numCapVertices;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.useWorldSpace = true;

        line.positionCount = 2;
        line.SetPosition(0, start);
        line.SetPosition(1, endPoint);

        Destroy(line.gameObject, tracerDuration);
    }

    // four short diagonal lines with a gap in the middle (a classic hit marker X)
    Sprite MakeHitMarkerSprite()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;   // -1 to 1
                float dy = (y + 0.5f) / size * 2f - 1f;

                // distance to the nearest diagonal
                float lineDistance = Mathf.Min(Mathf.Abs(dx - dy), Mathf.Abs(dx + dy)) / 1.414f;
                float fromCenter = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));

                float line = Mathf.Clamp01(1f - (lineDistance - 0.06f) / 0.04f);    // thickness + soft edge
                float gap = Mathf.Clamp01((fromCenter - 0.3f) / 0.05f);            // empty middle
                float ends = Mathf.Clamp01((0.95f - fromCenter) / 0.05f);          // rounded-off ends

                pixels[y * size + x] = new Color(1f, 1f, 1f, line * gap * ends);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    void ShowHitMarker(bool headshot)
    {
        if (hitMarker == null)
            return;

        // headshots: gold and a bit bigger
        hitMarker.color = headshot ? headshotMarkerColor : hitMarkerColor;
        hitMarker.rectTransform.localScale = Vector3.one * (headshot ? 1.4f : 1f);

        hitMarker.enabled = true;
        hitMarkerTimer = hitMarkerDuration;
    }

    void PlaySound(AudioClip clip)
    {
        if (audioSource == null || clip == null)
            return;

        // random pitch so it doesn't sound the same every time
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(clip);
    }

    void UpdateEffectTimers()
    {
        if (muzzleLight != null && muzzleLight.enabled)
        {
            muzzleLightTimer -= Time.deltaTime;

            if (muzzleLightTimer <= 0f)
                muzzleLight.enabled = false;
        }

        if (tracer != null && tracer.enabled)
        {
            tracerTimer -= Time.deltaTime;

            if (tracerTimer <= 0f)
                tracer.enabled = false;
        }

        if (hitMarker != null && hitMarker.enabled)
        {
            hitMarkerTimer -= Time.deltaTime;

            if (hitMarkerTimer <= 0f)
                hitMarker.enabled = false;
        }
    }

    public void CollectWeapon(WeaponType weapon)
    {
        EquipWeapon(weapon);
    }

    void EquipWeapon(WeaponType weapon)
    {
        currentWeapon = weapon;

        // set weapon stats
        switch (currentWeapon)
        {
            case WeaponType.Pistol:
                damage = 2;
                range = 20f;
                fireRate = 0.35f;

                magazineSize = 12;
                reserveAmmo = 0;
                maxReserveAmmo = 0;
                reloadTime = 1.2f;
                break;

            case WeaponType.AssaultRifle:
                damage = 2;
                range = 30f;
                fireRate = 0.12f;

                magazineSize = 30;
                reserveAmmo = 150;
                maxReserveAmmo = 150;
                reloadTime = 1.5f;
                break;

            case WeaponType.Shotgun:
                damage = 2;                 // per pellet
                range = 10f;
                fireRate = 0.8f;

                magazineSize = 8;
                reserveAmmo = 32;
                maxReserveAmmo = 32;
                reloadTime = 1.8f;
                break;
        }

        currentAmmo = magazineSize;
        isReloading = false;
        reloadTimer = 0f;
        nextFireTime = Time.time;

        // show the right gun model and put the muzzle flash at its barrel
        if (viewModel != null)
        {
            viewModel.Show(currentWeapon);
            viewModel.MoveMuzzlePoint(muzzlePoint);
        }

        UpdateAmmoUI();
        UpdateWeaponUI();
    }

    void Reload()
    {
        if (isReloading || currentAmmo >= magazineSize)
            return;

        // switch to pistol if the weapon has no ammo
        if (currentWeapon != WeaponType.Pistol &&
            reserveAmmo <= 0)
        {
            EquipWeapon(WeaponType.Pistol);
            return;
        }

        isReloading = true;
        reloadTimer = reloadTime;

        if (viewModel != null)
            viewModel.PlayReload(reloadTime);

        if (ammoText != null)
            ammoText.text = "RELOADING...";

        PlaySound(reloadSound);
    }

    void FinishReload()
    {
        // pistol has unlimited reserve ammo
        if (currentWeapon == WeaponType.Pistol)
        {
            currentAmmo = magazineSize;
        }
        else
        {
            int ammoNeeded = magazineSize - currentAmmo;
            int ammoToLoad = Mathf.Min(ammoNeeded, reserveAmmo);

            currentAmmo += ammoToLoad;
            reserveAmmo -= ammoToLoad;
        }

        isReloading = false;
        reloadTimer = 0f;

        UpdateAmmoUI();
    }

    public void AddAmmo(int amount)
    {
        // pistol does not need ammo pickups
        if (currentWeapon == WeaponType.Pistol)
            return;

        reserveAmmo = Mathf.Min(
            reserveAmmo + amount,
            maxReserveAmmo
        );

        UpdateAmmoUI();
    }

    void UpdateAmmoUI()
    {
        if (ammoText == null)
            return;

        // display unlimited pistol ammo
        if (currentWeapon == WeaponType.Pistol)
            ammoText.text = currentAmmo + " / ∞";
        else
            ammoText.text = currentAmmo + " / " + reserveAmmo;
    }

    void UpdateWeaponUI()
    {
        if (weaponText == null)
            return;

        switch (currentWeapon)
        {
            case WeaponType.Pistol:
                weaponText.text = "PISTOL";
                break;

            case WeaponType.AssaultRifle:
                weaponText.text = "ASSAULT RIFLE";
                break;

            case WeaponType.Shotgun:
                weaponText.text = "SHOTGUN";
                break;
        }
    }
}