using UnityEngine;
using UnityEngine.AI;

public enum ZombieVariantType
{
    Normal,
    Runner,     // faster, less health
    Dodger,     // dashes side to side while chasing
    Brute       // big, slow, lots of health, hits hard (every 5 waves)
}

// Added to a zombie by WaveManager when it spawns as a variant.
// Runs after ZombieAI so its animator speed isn't overwritten by ZombieAI.
[DefaultExecutionOrder(100)]
public class ZombieVariant : MonoBehaviour
{
    [Header("Runner")]
    public float runnerSpeedMultiplier = 1.9f;
    public float runnerAnimationSpeed = 1.75f;   // so the legs keep up with the speed
    public int runnerHealth = 3;
    public float runnerScale = 0.9f;
    public Color runnerTint = new Color(1f, 0.7f, 0.55f);

    [Header("Dodger")]
    public float dodgerSpeedMultiplier = 1.1f;
    public int dodgerHealth = 10;
    public Color dodgerTint = new Color(0.6f, 0.8f, 1f);

    [Header("Brute")]
    public float bruteSpeedMultiplier = 0.7f;
    public float bruteAnimationSpeed = 0.75f;
    public int bruteHealth = 36;
    public float bruteScale = 1.4f;
    public int bruteDamage = 25;
    public float bruteAttackRange = 2.1f;      // longer arms
    public Color bruteTint = new Color(0.75f, 0.45f, 0.45f);

    [Header("Dodger Dash")]
    public float dashSpeed = 15f;             // sideways speed during a dash
    public float dashDuration = 0.24f;        // distance = dashSpeed x dashDuration
    public float minTimeBetweenDashes = 0.5f;
    public float maxTimeBetweenDashes = 1.2f;
    public float dashStartRange = 12f;        // only dash when this close to the player
    public float dashStopRange = 2.5f;        // stop dashing when this close (so it can attack)

    public ZombieVariantType Type { get; private set; }
    public float SpeedMultiplier { get; private set; } = 1f;

    private NavMeshAgent agent;
    private Animator animator;
    private Transform player;
    private Sandevistan sandevistan;

    private float animationSpeed = 1f;
    private float dashTimer;
    private float dashCooldown;
    private Vector3 dashDirection;
    private float lastSide = 1f;

    // called by WaveManager right after the zombie is spawned
    public void Setup(ZombieVariantType type)
    {
        Type = type;

        ZombieHealth health = GetComponent<ZombieHealth>();

        switch (type)
        {
            case ZombieVariantType.Runner:
                SpeedMultiplier = runnerSpeedMultiplier;
                animationSpeed = runnerAnimationSpeed;
                transform.localScale *= runnerScale;

                if (health != null)
                    health.health = runnerHealth;

                Tint(runnerTint);
                break;

            case ZombieVariantType.Dodger:
                SpeedMultiplier = dodgerSpeedMultiplier;

                if (health != null)
                    health.health = dodgerHealth;

                Tint(dodgerTint);
                break;

            case ZombieVariantType.Brute:
                SpeedMultiplier = bruteSpeedMultiplier;
                animationSpeed = bruteAnimationSpeed;
                transform.localScale *= bruteScale;

                if (health != null)
                    health.health = bruteHealth;

                ZombieAI ai = GetComponent<ZombieAI>();

                if (ai != null)
                {
                    ai.attackDamage = bruteDamage;
                    ai.attackRange = bruteAttackRange;
                }

                Tint(bruteTint);
                break;
        }

        gameObject.name = "Zombie (" + type + ")";
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            sandevistan = playerObject.GetComponent<Sandevistan>();
        }

        // random start so dodgers don't all dash at the same time
        dashCooldown = Random.Range(minTimeBetweenDashes, maxTimeBetweenDashes);
        lastSide = Random.value < 0.5f ? -1f : 1f;
    }

    void Update()
    {
        // speed up the animation (same Sandevistan slowdown ZombieAI uses)
        if (animator != null && animationSpeed != 1f)
        {
            float baseSpeed = 1f;

            if (sandevistan != null && sandevistan.IsActive)
                baseSpeed = sandevistan.slowMultiplier;

            animator.speed = baseSpeed * animationSpeed;
        }

        if (Type == ZombieVariantType.Dodger)
            UpdateDash();
    }

    void UpdateDash()
    {
        if (agent == null || player == null || !agent.isOnNavMesh)
            return;

        // dashes slow down during Sandevistan like everything else
        float timeScale = 1f;

        if (sandevistan != null && sandevistan.IsActive)
            timeScale = sandevistan.slowMultiplier;

        float delta = Time.deltaTime * timeScale;

        // in the middle of a dash
        if (dashTimer > 0f)
        {
            agent.Move(dashDirection * dashSpeed * delta);
            dashTimer -= delta;
            return;
        }

        dashCooldown -= delta;

        if (dashCooldown > 0f || agent.isStopped)
            return;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (distance > dashStartRange || distance < dashStopRange)
            return;

        // mostly alternate left/right so it zig-zags, sometimes repeat a side
        float side = Random.value < 0.75f ? -lastSide : lastSide;
        lastSide = side;

        dashDirection = Vector3.Cross(Vector3.up, toPlayer.normalized) * side;
        dashTimer = dashDuration;
        dashCooldown = Random.Range(minTimeBetweenDashes, maxTimeBetweenDashes);
    }

    void Tint(Color color)
    {
        // material instances, so ZombieHitFlash's red flash still works on top
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            foreach (Material m in r.materials)
            {
                if (m.HasProperty("_BaseColor"))
                    m.SetColor("_BaseColor", m.GetColor("_BaseColor") * color);

                if (m.HasProperty("_Color"))
                    m.SetColor("_Color", m.GetColor("_Color") * color);
            }
        }
    }
}
