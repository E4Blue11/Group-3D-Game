using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class ZombieAI : MonoBehaviour
{
    [Header("Movement")]
    public float detectionRange = 20f;
    public float attackRange = 1.5f;
    public float turnSpeed = 8f;

    [Header("Attack")]
    public int attackDamage = 10;
    public float attackCooldown = 1.5f;

    [Header("Animation")]
    public Animator animator;

    // true = damage from the animation event, false = damage after attackHitDelay
    public bool useAnimationEvent = false;
    public float attackHitDelay = 0.5f;
    public float hitRangeBonus = 0.5f;

    [Header("Sounds")]
    public AudioSource audioSource;
    public AudioClip[] groanSounds;            // random zombie noises
    public AudioClip attackSound;
    public float minGroanTime = 3f;
    public float maxGroanTime = 8f;

    private float groanTimer;
    private Transform player;
    private PlayerHealth playerHealth;
    private NavMeshAgent agent;
    private Sandevistan sandevistan;
    private float attackTimer;

    private bool waitingForHit;
    private float hitTimer;

    // names need to match the Animator
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int AttackParam = Animator.StringToHash("Attack");

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        // random start so all zombies dont groan at the same time
        groanTimer = Random.Range(minGroanTime, maxGroanTime);

        // find the player
        GameObject playerObject =
            GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerHealth = playerObject.GetComponent<PlayerHealth>();
            sandevistan = playerObject.GetComponent<Sandevistan>();
        }
    }

    void Update()
    {
        if (player == null || !agent.isOnNavMesh)
            return;

        float distance = Vector3.Distance(
            transform.position,
            player.position
        );

        // chase the player
        if (distance <= detectionRange &&
            distance > attackRange)
        {
            agent.isStopped = false;
            agent.SetDestination(player.position);
        }
        else
        {
            agent.isStopped = true;
        }

        // slow attack timer during Sandevistan
        float attackSpeed = 1f;

        if (sandevistan != null && sandevistan.IsActive)
            attackSpeed = sandevistan.slowMultiplier;

        attackTimer -= Time.deltaTime * attackSpeed;

        // turn towards the player when attacking
        if (distance <= attackRange)
            FacePlayer();

        // attack when close enough
        if (distance <= attackRange &&
            attackTimer <= 0f &&
            !waitingForHit)
        {
            StartAttack();
        }

        // damage with timer if not using the animation event
        if (waitingForHit && !useAnimationEvent)
        {
            hitTimer -= Time.deltaTime * attackSpeed;

            if (hitTimer <= 0f)
                AttackHit();
        }

        UpdateAnimator(attackSpeed);
        UpdateGroans(distance);
    }

    void StartAttack()
    {
        attackTimer = attackCooldown;
        waitingForHit = true;
        hitTimer = attackHitDelay;

        if (animator != null)
            animator.SetTrigger(AttackParam);

        if (audioSource != null && attackSound != null)
            audioSource.PlayOneShot(attackSound);
    }

    void UpdateGroans(float distance)
    {
        if (audioSource == null || groanSounds == null || groanSounds.Length == 0)
            return;

        // only groan when chasing the player
        if (distance > detectionRange)
            return;

        groanTimer -= Time.deltaTime;

        if (groanTimer <= 0f)
        {
            AudioClip clip = groanSounds[Random.Range(0, groanSounds.Length)];

            if (clip != null)
            {
                audioSource.pitch = Random.Range(0.85f, 1.1f);
                audioSource.PlayOneShot(clip);
            }

            groanTimer = Random.Range(minGroanTime, maxGroanTime);
        }
    }

    // called by the timer or by the animation event
    public void AttackHit()
    {
        if (!waitingForHit)
            return;

        waitingForHit = false;

        if (playerHealth == null || player == null)
            return;

        // player can dodge if they back up
        float distance = Vector3.Distance(
            transform.position,
            player.position
        );

        if (distance <= attackRange + hitRangeBonus)
            playerHealth.TakeDamage(attackDamage);
    }

    void FacePlayer()
    {
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );
    }

    void UpdateAnimator(float animationSpeed)
    {
        if (animator == null)
            return;

        // walk or idle depending on speed
        animator.SetFloat(SpeedParam, agent.velocity.magnitude);

        // slow animations during Sandevistan
        animator.speed = animationSpeed;
    }
}