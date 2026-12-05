using UnityEngine;

// goes on the zombie model, animation events only work on the object with the Animator so this sends it to ZombieAI
public class ZombieAnimationEvents : MonoBehaviour
{
    private ZombieAI zombieAI;

    void Start()
    {
        zombieAI = GetComponentInParent<ZombieAI>();
    }

    // called by the animation event in the attack animation
    public void AttackHit()
    {
        if (zombieAI != null)
            zombieAI.AttackHit();
    }
}
