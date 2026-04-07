using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GuardBoyAbility : Ability
{
    [Header("Shield Wall")]
    [SerializeField] private float duration = 10f;
    [SerializeField] private int maxCharges = 2;
    [SerializeField] private float spawnDistance = 1.8f;
    [SerializeField] private float wallWidth = 3.5f;
    [SerializeField] private float wallHeight = 2.4f;
    [SerializeField] private float wallThickness = 0.35f;
    [SerializeField] private Vector3 wallOffset = new Vector3(0f, 1.2f, 0f);

    private readonly List<GuardShieldWall> activeShieldWalls = new List<GuardShieldWall>();
    private int remainingCharges;

    private void Awake()
    {
        cooldown = 15f;
        remainingCharges = maxCharges;
    }

    public override void Use(GameObject player)
    {
        if (!canUse) return;

        GuardShieldWall shieldWall = CreateShieldWall(player.transform);
        if (shieldWall == null)
        {
            return;
        }

        activeShieldWalls.Add(shieldWall);
        remainingCharges--;

        if (remainingCharges <= 0)
        {
            canUse = false;
            remainingCooldown = cooldown;
            StartCoroutine(GuardCooldownRoutine());
        }
    }

    private GuardShieldWall CreateShieldWall(Transform playerTransform)
    {
        GameObject shieldPrefab = Resources.Load<GameObject>("Prefabs/GuardShieldWall");
        GameObject shieldObject;

        if (shieldPrefab != null)
        {
            shieldObject = Instantiate(shieldPrefab);
        }
        else
        {
            shieldObject = CreateFallbackShieldWall();
        }

        Vector3 forward = playerTransform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();

        shieldObject.transform.position =
            playerTransform.position + wallOffset + (forward * spawnDistance);
        shieldObject.transform.rotation = Quaternion.LookRotation(forward);

        GuardShieldWall shieldWall = shieldObject.GetComponent<GuardShieldWall>();
        if (shieldWall == null)
        {
            shieldWall = shieldObject.AddComponent<GuardShieldWall>();
        }

        shieldWall.Configure(wallWidth, wallHeight, wallThickness);
        shieldWall.Initialize(playerTransform.gameObject, duration);
        StartCoroutine(RemoveWallReferenceAfterDelay(shieldWall, duration));
        return shieldWall;
    }

    private GameObject CreateFallbackShieldWall()
    {
        GameObject root = new GameObject("GuardShieldWall");
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.size = new Vector3(wallWidth, wallHeight, wallThickness);

        AudioSource audioSource = root.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = 1f;
        audioSource.maxDistance = 12f;
        audioSource.volume = 0.55f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);

        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
        {
            Destroy(visualCollider);
        }

        GameObject burst = new GameObject("SpawnBurst");
        burst.transform.SetParent(root.transform, false);
        ParticleSystem particleSystem = burst.AddComponent<ParticleSystem>();
        var main = particleSystem.main;
        main.duration = 0.3f;
        main.startLifetime = 0.2f;
        main.startSpeed = 2f;
        main.startSize = 0.18f;
        main.maxParticles = 16;
        main.loop = false;
        main.playOnAwake = false;

        var emission = particleSystem.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        root.AddComponent<GuardShieldWall>();
        return root;
    }

    private IEnumerator RemoveWallReferenceAfterDelay(GuardShieldWall shieldWall, float delay)
    {
        yield return new WaitForSeconds(delay);
        activeShieldWalls.Remove(shieldWall);
    }

    private IEnumerator GuardCooldownRoutine()
    {
        yield return StartCoroutine(CooldownRoutine());
        remainingCharges = maxCharges;
    }

    public override float GetCooldownProgress()
    {
        if (remainingCharges > 0)
        {
            return 0f;
        }

        return base.GetCooldownProgress();
    }

    public override float GetRemainingCooldown()
    {
        if (remainingCharges > 0)
        {
            return 0f;
        }

        return base.GetRemainingCooldown();
    }
}
