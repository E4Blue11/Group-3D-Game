using UnityEngine;

// Added to ejected shell casings by WeaponViewModel: plays a clink when it lands, then disappears.
public class ShellCasing : MonoBehaviour
{
    public AudioClip[] sounds;
    public float volume = 0.25f;
    public float lifetime = 4f;

    private bool played;

    void Start()
    {
        Destroy(gameObject, lifetime);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (played || sounds == null || sounds.Length == 0)
            return;

        // only clink on a real hit, not when it's resting
        if (collision.relativeVelocity.magnitude < 0.5f)
            return;

        played = true;

        AudioClip clip = sounds[Random.Range(0, sounds.Length)];

        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, transform.position, volume);
    }
}
