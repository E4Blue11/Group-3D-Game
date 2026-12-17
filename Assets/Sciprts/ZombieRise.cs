using UnityEngine;
using UnityEngine.AI;

// Zombie climbs up out of the floor when it spawns, then starts chasing.
// WaveManager adds this to every zombie it spawns.
public class ZombieRise : MonoBehaviour
{
    public float riseTime = 1.3f;
    public float depth = 1.9f;          // how far below the floor it starts
    public float maxStartDelay = 0.7f;  // random delay so a wave doesn't rise all at once

    private ZombieAI ai;
    private NavMeshAgent agent;
    private Collider hitbox;
    private Transform visual;
    private Vector3 visualPosition;
    private float delay;
    private float timer;
    private bool groaned;

    void Awake()
    {
        ai = GetComponent<ZombieAI>();
        agent = GetComponent<NavMeshAgent>();
        hitbox = GetComponent<Collider>();

        // the model is the child with the Animator
        Animator animator = GetComponentInChildren<Animator>();

        if (animator != null && animator.transform != transform)
            visual = animator.transform;
        else if (transform.childCount > 0)
            visual = transform.GetChild(0);

        // no chasing, attacking or getting shot while underground
        if (ai != null)
            ai.enabled = false;

        if (hitbox != null)
            hitbox.enabled = false;

        if (visual != null)
        {
            visualPosition = visual.localPosition;
            visual.localPosition = visualPosition + Vector3.down * depth;
        }

        delay = Random.Range(0f, maxStartDelay);
    }

    void Update()
    {
        // keep it in place while rising
        if (agent != null && agent.isOnNavMesh)
            agent.isStopped = true;

        if (delay > 0f)
        {
            delay -= Time.deltaTime;
            return;
        }

        if (!groaned)
        {
            groaned = true;
            PlayGroan();
        }

        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / riseTime);
        float eased = 1f - (1f - t) * (1f - t) * (1f - t);   // fast at first, slows at the top

        if (visual != null)
        {
            // a little side-to-side shake while climbing
            float shake = Mathf.Sin(timer * 40f) * 0.02f * (1f - t);
            visual.localPosition = visualPosition + new Vector3(shake, -depth * (1f - eased), 0f);
        }

        if (t >= 1f)
            Finish();
    }

    void PlayGroan()
    {
        if (ai == null || ai.groanSounds == null || ai.groanSounds.Length == 0)
            return;

        AudioSource source = ai.audioSource != null ? ai.audioSource : GetComponent<AudioSource>();
        AudioClip clip = ai.groanSounds[Random.Range(0, ai.groanSounds.Length)];

        if (source != null && clip != null)
            source.PlayOneShot(clip);
    }

    void Finish()
    {
        if (visual != null)
            visual.localPosition = visualPosition;

        if (hitbox != null)
            hitbox.enabled = true;

        if (agent != null && agent.isOnNavMesh)
            agent.isStopped = false;

        if (ai != null)
            ai.enabled = true;

        Destroy(this);
    }
}
