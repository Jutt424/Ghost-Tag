using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GuardShieldWall : MonoBehaviour
{
    [SerializeField] private BoxCollider wallCollider;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Renderer visualRenderer;
    [SerializeField] private ParticleSystem spawnBurst;
    [SerializeField] private AudioSource audioSource;

    private readonly List<Collider> ignoredColliders = new List<Collider>();
    private Material runtimeMaterial;

    private void Awake()
    {
        EnsureReferences();
        ApplyVisualStyle();
    }

    public void Configure(float width, float height, float thickness)
    {
        EnsureReferences();

        if (wallCollider != null)
        {
            wallCollider.size = new Vector3(width, height, thickness);
            wallCollider.center = Vector3.zero;
        }

        if (visualRoot != null)
        {
            visualRoot.localScale = new Vector3(width, height, thickness * 0.6f);
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
        }
    }

    public void Initialize(GameObject owner, float lifetime)
    {
        EnsureReferences();
        IgnoreOwnerCollisions(owner);
        PlaySpawnEffects();
        StartCoroutine(DestroyAfterDelay(lifetime));
    }

    private void EnsureReferences()
    {
        if (wallCollider == null)
        {
            wallCollider = GetComponent<BoxCollider>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (visualRoot == null)
        {
            Transform child = transform.Find("Visual");
            if (child != null)
            {
                visualRoot = child;
            }
        }

        if (visualRenderer == null && visualRoot != null)
        {
            visualRenderer = visualRoot.GetComponent<Renderer>();
        }

        if (spawnBurst == null)
        {
            Transform burst = transform.Find("SpawnBurst");
            if (burst != null)
            {
                spawnBurst = burst.GetComponent<ParticleSystem>();
            }
        }
    }

    private void IgnoreOwnerCollisions(GameObject owner)
    {
        if (owner == null || wallCollider == null)
        {
            return;
        }

        Collider[] ownerColliders = owner.GetComponentsInChildren<Collider>(true);
        foreach (Collider ownerCollider in ownerColliders)
        {
            if (ownerCollider == null)
            {
                continue;
            }

            Physics.IgnoreCollision(wallCollider, ownerCollider, true);
            ignoredColliders.Add(ownerCollider);
        }
    }

    private void ApplyVisualStyle()
    {
        if (visualRenderer == null)
        {
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            return;
        }

        runtimeMaterial = new Material(shader);

        Color baseColor = new Color(0.2f, 0.78f, 1f, 0.32f);
        Color emissionColor = new Color(0.08f, 0.45f, 0.7f, 1f);

        if (runtimeMaterial.HasProperty("_BaseColor"))
        {
            runtimeMaterial.SetColor("_BaseColor", baseColor);
        }

        if (runtimeMaterial.HasProperty("_Color"))
        {
            runtimeMaterial.SetColor("_Color", baseColor);
        }

        if (runtimeMaterial.HasProperty("_Surface"))
        {
            runtimeMaterial.SetFloat("_Surface", 1f);
        }

        if (runtimeMaterial.HasProperty("_Blend"))
        {
            runtimeMaterial.SetFloat("_Blend", 0f);
        }

        if (runtimeMaterial.HasProperty("_SrcBlend"))
        {
            runtimeMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        }

        if (runtimeMaterial.HasProperty("_DstBlend"))
        {
            runtimeMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        }

        if (runtimeMaterial.HasProperty("_ZWrite"))
        {
            runtimeMaterial.SetFloat("_ZWrite", 0f);
        }

        runtimeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        runtimeMaterial.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        runtimeMaterial.EnableKeyword("_EMISSION");
        runtimeMaterial.renderQueue = (int)RenderQueue.Transparent;

        if (runtimeMaterial.HasProperty("_EmissionColor"))
        {
            runtimeMaterial.SetColor("_EmissionColor", emissionColor);
        }

        visualRenderer.shadowCastingMode = ShadowCastingMode.Off;
        visualRenderer.receiveShadows = false;
        visualRenderer.material = runtimeMaterial;
    }

    private void PlaySpawnEffects()
    {
        if (spawnBurst != null)
        {
            spawnBurst.Play();
        }

        if (audioSource == null)
        {
            return;
        }

        if (audioSource.clip == null)
        {
            audioSource.clip = CreateShieldSpawnClip();
        }

        audioSource.Play();
    }

    private AudioClip CreateShieldSpawnClip()
    {
        const int sampleRate = 44100;
        const float clipLength = 0.25f;
        int sampleCount = Mathf.FloorToInt(sampleRate * clipLength);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = 1f - (i / (float)sampleCount);
            float tone = Mathf.Sin(2f * Mathf.PI * 640f * t);
            float shimmer = Mathf.Sin(2f * Mathf.PI * 920f * t) * 0.35f;
            samples[i] = (tone + shimmer) * 0.12f * envelope;
        }

        AudioClip clip = AudioClip.Create("GuardShieldSpawn", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private IEnumerator DestroyAfterDelay(float lifetime)
    {
        yield return new WaitForSeconds(lifetime);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (wallCollider != null)
        {
            foreach (Collider ignoredCollider in ignoredColliders)
            {
                if (ignoredCollider != null)
                {
                    Physics.IgnoreCollision(wallCollider, ignoredCollider, false);
                }
            }
        }

        if (runtimeMaterial != null)
        {
            Destroy(runtimeMaterial);
        }
    }
}
