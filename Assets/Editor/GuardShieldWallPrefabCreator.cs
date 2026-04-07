using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

public static class GuardShieldWallPrefabCreator
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string PrefabsFolder = "Assets/Resources/Prefabs";
    private const string PrefabPath = "Assets/Resources/Prefabs/GuardShieldWall.prefab";

    [DidReloadScripts]
    private static void EnsurePrefabExists()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            return;
        }

        if (!AssetDatabase.IsValidFolder(ResourcesFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        if (!AssetDatabase.IsValidFolder(PrefabsFolder))
        {
            AssetDatabase.CreateFolder(ResourcesFolder, "Prefabs");
        }

        GameObject root = new GameObject("GuardShieldWall");
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.size = new Vector3(3.5f, 2.4f, 0.35f);

        AudioSource audioSource = root.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = 1f;
        audioSource.maxDistance = 12f;
        audioSource.volume = 0.55f;

        root.AddComponent<GuardShieldWall>();

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = new Vector3(3.5f, 2.4f, 0.22f);

        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
        {
            Object.DestroyImmediate(visualCollider);
        }

        ParticleSystem spawnBurst = CreateSpawnBurst(root.transform);
        spawnBurst.name = "SpawnBurst";

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static ParticleSystem CreateSpawnBurst(Transform parent)
    {
        GameObject burstObject = new GameObject("SpawnBurst");
        burstObject.transform.SetParent(parent, false);

        ParticleSystem particleSystem = burstObject.AddComponent<ParticleSystem>();
        var main = particleSystem.main;
        main.duration = 0.35f;
        main.startLifetime = 0.22f;
        main.startSpeed = 2f;
        main.startSize = 0.18f;
        main.startColor = new Color(0.45f, 0.9f, 1f, 0.85f);
        main.maxParticles = 18;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = particleSystem.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        var shape = particleSystem.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(3.2f, 2.1f, 0.1f);

        var colorOverLifetime = particleSystem.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.55f, 0.95f, 1f), 0f),
                new GradientColorKey(new Color(0.18f, 0.62f, 1f), 1f),
            },
            new[]
            {
                new GradientAlphaKey(0.8f, 0f),
                new GradientAlphaKey(0f, 1f),
            });
        colorOverLifetime.color = gradient;

        var sizeOverLifetime = particleSystem.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 1f);
        sizeCurve.AddKey(1f, 0.25f);
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        return particleSystem;
    }
}
