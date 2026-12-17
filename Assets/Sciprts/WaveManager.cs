using UnityEngine;
using UnityEngine.AI;
using TMPro;

public class WaveManager : MonoBehaviour
{
    [Header("Zombies")]
    public GameObject zombiePrefab;

    public int startingZombies = 4;
    public int extraZombiesPerWave = 1;
    public float timeBetweenWaves = 3f;        // also the countdown length

    [Header("Zombie Variants")]
    public int runnerStartWave = 2;
    [Range(0f, 1f)] public float runnerChance = 0.3f;

    public int dodgerStartWave = 4;
    [Range(0f, 1f)] public float dodgerChance = 0.25f;

    public int bruteEveryWaves = 5;            // wave 5 gets 1 brute, wave 10 gets 2, ...

    [Header("Zombie Difficulty")]
    public float baseZombieSpeed = 1.5f;
    public float speedIncreaseEveryFiveWaves = 0.25f;

    [Header("Arena")]
    public Vector2 arenaMin = new Vector2(-11.5f, -11.5f);
    public Vector2 arenaMax = new Vector2(11.5f, 11.5f);

    public float minimumDistanceFromPlayer = 3f;

    [Header("UI")]
    public TMP_Text waveText;

    private Transform player;
    private int currentWave = 1;
    private bool waitingForNextWave;
    private float waveTimer;
    private GameHUD hud;

    public int CurrentWave => currentWave;

    void Start()
    {
        // Find the player
        GameObject playerObject =
            GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
            player = playerObject.transform;

        // score, banners and damage feedback (made automatically if it's not in the scene)
        hud = GameHUD.Instance;

        if (hud == null)
            hud = new GameObject("GameHUD").AddComponent<GameHUD>();

        UpdateWaveUI();
        SpawnWave();
    }

    void Update()
    {
        // Check if all zombies are defeated
        if (!waitingForNextWave &&
            FindObjectsByType<ZombieHealth>().Length == 0)
        {
            waitingForNextWave = true;
            waveTimer = timeBetweenWaves;

            if (hud != null)
                hud.WaveCleared(currentWave);

            Debug.Log("Wave cleared!");
        }

        // Wait before starting the next wave
        if (waitingForNextWave)
        {
            waveTimer -= Time.deltaTime;

            // countdown banner
            if (hud != null)
                hud.ShowCountdown(currentWave, Mathf.CeilToInt(Mathf.Max(waveTimer, 0f)));

            if (waveTimer <= 0f)
            {
                currentWave++;
                waitingForNextWave = false;

                UpdateWaveUI();
                SpawnWave();
            }
        }
    }

    bool IsBruteWave(int wave)
    {
        return bruteEveryWaves > 0 && wave % bruteEveryWaves == 0;
    }

    void SpawnWave()
    {
        // Calculate zombies for this wave
        int zombiesThisWave =
            startingZombies +
            (currentWave - 1) * extraZombiesPerWave;

        int brutesThisWave =
            IsBruteWave(currentWave) ? currentWave / bruteEveryWaves : 0;

        // Increase zombie speed every five waves
        int speedIncreaseCount = currentWave / 5;

        float currentZombieSpeed =
            baseZombieSpeed +
            speedIncreaseCount *
            speedIncreaseEveryFiveWaves;

        Debug.Log(
            "Starting Wave " +
            currentWave +
            " with " +
            zombiesThisWave +
            " zombies and " +
            brutesThisWave +
            " brutes."
        );

        // "WAVE 5" banner
        if (hud != null)
        {
            string subtitle = "";

            if (brutesThisWave == 1)
                subtitle = "A BRUTE IS COMING";
            else if (brutesThisWave > 1)
                subtitle = brutesThisWave + " BRUTES ARE COMING";

            hud.ShowBanner("WAVE " + currentWave, subtitle, 2.5f);
        }

        // Spawn zombies on the NavMesh
        for (int i = 0; i < zombiesThisWave; i++)
            SpawnZombie(ChooseVariant(), currentZombieSpeed);

        for (int i = 0; i < brutesThisWave; i++)
            SpawnZombie(ZombieVariantType.Brute, currentZombieSpeed);
    }

    void SpawnZombie(ZombieVariantType variant, float zombieSpeed)
    {
        Vector3 spawnPosition = GetRandomSpawnPosition();

        GameObject newZombie = Instantiate(
            zombiePrefab,
            spawnPosition,
            Quaternion.identity
        );

        // random animation timing so zombies don't walk in sync
        Animator zombieAnimator =
            newZombie.GetComponentInChildren<Animator>();

        if (zombieAnimator != null)
        {
            zombieAnimator.SetFloat("CycleOffset", Random.value);
            zombieAnimator.SetFloat("WalkSpeed", Random.Range(0.9f, 1.1f));
        }

        // turn it into a runner, dodger or brute
        float speedMultiplier = 1f;

        if (variant != ZombieVariantType.Normal)
        {
            ZombieVariant zombieVariant =
                newZombie.AddComponent<ZombieVariant>();

            zombieVariant.Setup(variant);
            speedMultiplier = zombieVariant.SpeedMultiplier;
        }

        NavMeshAgent agent =
            newZombie.GetComponent<NavMeshAgent>();

        if (agent != null)
            agent.speed = zombieSpeed * speedMultiplier;

        CenterHitbox(newZombie);

        // climb out of the ground (after the hitbox is measured)
        newZombie.AddComponent<ZombieRise>();
    }

    // The zombie model is offset from the root, so the capsule collider (the hitbox)
    // didn't line up with the body and shots on one side went through.
    // This moves the capsule to the middle of the visible model.
    void CenterHitbox(GameObject zombie)
    {
        CapsuleCollider capsule = zombie.GetComponent<CapsuleCollider>();
        Renderer[] renderers = zombie.GetComponentsInChildren<Renderer>();

        if (capsule == null || renderers.Length == 0)
            return;

        Bounds bounds = renderers[0].bounds;

        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);

        Vector3 localCenter = zombie.transform.InverseTransformPoint(bounds.center);

        // only move it sideways (not forward, the arms stick out in front), keep the height the same
        capsule.center = new Vector3(localCenter.x, capsule.center.y, capsule.center.z);
    }

    ZombieVariantType ChooseVariant()
    {
        float roll = Random.value;

        if (currentWave >= dodgerStartWave)
        {
            if (roll < dodgerChance)
                return ZombieVariantType.Dodger;

            roll -= dodgerChance;
        }

        if (currentWave >= runnerStartWave && roll < runnerChance)
            return ZombieVariantType.Runner;

        return ZombieVariantType.Normal;
    }

    Vector3 GetRandomSpawnPosition()
    {
        // Find a random walkable position
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float randomX =
                Random.Range(arenaMin.x, arenaMax.x);

            float randomZ =
                Random.Range(arenaMin.y, arenaMax.y);

            Vector3 randomPosition =
                new Vector3(randomX, 0f, randomZ);

            if (player != null &&
                Vector3.Distance(
                    randomPosition,
                    player.position
                ) < minimumDistanceFromPlayer)
            {
                continue;
            }

            if (NavMesh.SamplePosition(
                randomPosition,
                out NavMeshHit hit,
                2f,
                NavMesh.AllAreas))
            {
                return hit.position + Vector3.up;
            }
        }

        return new Vector3(5f, 1f, 5f);
    }

    void UpdateWaveUI()
    {
        // Display the current wave
        if (waveText != null)
            waveText.text = "Wave: " + currentWave;
    }
}
