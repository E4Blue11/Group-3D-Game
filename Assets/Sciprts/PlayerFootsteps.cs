using UnityEngine;

// Footstep loop while the player walks/runs on the ground (sounds from the Low Poly Shooter Pack).
// PlayerShooting adds this automatically if it's not on the player.
public class PlayerFootsteps : MonoBehaviour
{
    const string SoundPath =
        "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Audio/SFX/Character/Movement/";

    public AudioClip walkLoop;          // S_CH_Loop_Walking
    public AudioClip runLoop;           // S_CH_Loop_Running
    public float runSpeed = 4.5f;       // faster than this uses the running loop
    public float volume = 0.35f;
    public float fadeSpeed = 4f;

    private CharacterController controller;
    private AudioSource source;

#if UNITY_EDITOR
    void Reset()
    {
        LoadDefaultSounds();
    }

    void LoadDefaultSounds()
    {
        if (walkLoop == null)
            walkLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath + "S_CH_Loop_Walking.wav");

        if (runLoop == null)
            runLoop = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath + "S_CH_Loop_Running.wav");
    }
#endif

    void Awake()
    {
#if UNITY_EDITOR
        LoadDefaultSounds();
#endif
        controller = GetComponent<CharacterController>();

        source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
    }

    void Update()
    {
        if (controller == null)
            return;

        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;

        bool moving = controller.isGrounded && speed > 0.5f && Time.timeScale > 0f;
        AudioClip wanted = speed >= runSpeed ? runLoop : walkLoop;

        if (moving && wanted != null)
        {
            if (source.clip != wanted)
            {
                source.clip = wanted;
                source.Play();
            }
            else if (!source.isPlaying)
            {
                source.Play();
            }
        }

        // fade in when moving, out when stopped
        source.volume = Mathf.MoveTowards(source.volume, moving ? volume : 0f, fadeSpeed * Time.unscaledDeltaTime);

        if (!moving && source.volume <= 0f && source.isPlaying)
            source.Pause();
    }
}
