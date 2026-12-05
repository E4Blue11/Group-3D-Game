using UnityEngine;

// makes the zombie turn red for a sec when it gets shot (goes on the Zombie prefab)
public class ZombieHitFlash : MonoBehaviour
{
    public Color flashColor = new Color(1f, 0.2f, 0.2f);
    public float flashDuration = 0.08f;

    private Renderer[] zombieRenderers;
    private MaterialPropertyBlock propertyBlock;
    private float flashTimer;

    void Start()
    {
        zombieRenderers = GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();
    }

    public void Flash()
    {
        if (zombieRenderers == null)
            return;

        // _BaseColor for URP, _Color for normal shaders
        propertyBlock.SetColor("_BaseColor", flashColor);
        propertyBlock.SetColor("_Color", flashColor);

        foreach (Renderer r in zombieRenderers)
        {
            if (r != null)
                r.SetPropertyBlock(propertyBlock);
        }

        flashTimer = flashDuration;
    }

    void Update()
    {
        if (flashTimer <= 0f)
            return;

        flashTimer -= Time.deltaTime;

        // reset the color
        if (flashTimer <= 0f)
        {
            foreach (Renderer r in zombieRenderers)
            {
                if (r != null)
                    r.SetPropertyBlock(null);
            }
        }
    }
}
