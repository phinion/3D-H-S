using Attack;
using Enemies;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Builds the playable first encounter: enemy data, a hittable player, and Assets/Scenes/EnemyArena.unity.
// Menu: Tools > Combat > Build Enemy Arena. Batch: -executeMethod EnemyArenaSetup.Build
public static class EnemyArenaSetup
{
    public const string DataFolder = "Assets/Scripts/Enemy/Data";
    public const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
    public const string SourceScene = "Assets/Scenes/SampleScene.unity";
    public const string ArenaScene = "Assets/Scenes/EnemyArena.unity";
    const string NavMeshAsset = "Assets/Scenes/EnemyArena_NavMesh.asset";

    static void Set(Object owner, string field, System.Action<SerializedProperty> assign)
    {
        using var data = new SerializedObject(owner);
        assign(data.FindProperty(field));
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static T LoadOrCreate<T>(string name) where T : ScriptableObject
    {
        string path = $"{DataFolder}/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset) return asset;
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/Scripts/Enemy", "Data");
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // The single authored enemy attack: a forward box whose tip sits at EnemyAttackRunner.AuthoredReach.
    public static AttackSO EnsureAttack()
    {
        var attack = LoadOrCreate<AttackSO>("Enemy_Swipe");
        attack.Name = "Enemy Swipe";
        attack.Anim = "";
        attack.trackTarget = false;
        attack.timing = new AttackTiming
        {
            damage = new AttackWindow(0.4f, 0.6f),
            reaction = new HitReaction { damage = 0, knockback = 3f, stun = 0.3f, strength = 1 },
            motion = new StationaryMotion(),
            hitboxes = new[]
            {
                new HitboxShape
                {
                    kind = HitboxKind.Box, anchor = HitboxAnchor.Player,
                    offset = new Vector3(0, 1, 0.8f), size = new Vector3(1.4f, 1.6f, 1.6f)
                }
            }
        };
        EditorUtility.SetDirty(attack);
        return attack;
    }

    // Two configurations of the same behaviour. They differ only in data.
    public static (EnemyProfile grunt, EnemyProfile brute) EnsureProfiles()
    {
        var attack = EnsureAttack();
        var grunt = LoadOrCreate<EnemyProfile>("Grunt");
        grunt.attack = attack;
        grunt.maxHealth = 60; grunt.resistance = 0; grunt.knockbackResistance = 0; grunt.moveSpeed = 3.5f;
        grunt.reach = 1.6f; grunt.damage = 10; grunt.attackSeconds = 1.4f; grunt.recoverSeconds = 0.8f;

        var brute = LoadOrCreate<EnemyProfile>("Brute");
        brute.attack = attack;
        brute.maxHealth = 140; brute.resistance = 2; brute.knockbackResistance = 0.6f; brute.moveSpeed = 2.2f;
        brute.reach = 2.4f; brute.damage = 18; brute.attackSeconds = 1.8f; brute.recoverSeconds = 1.1f;
        EditorUtility.SetDirty(grunt);
        EditorUtility.SetDirty(brute);
        AssetDatabase.SaveAssets();
        return (grunt, brute);
    }

    // The player needs health and a Player-team hurtbox on the Hurtbox layer, otherwise enemy hits silently miss.
    public static void EquipPlayerPrefab()
    {
        var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            if (!root.GetComponent<PlayerHealth>()) root.AddComponent<PlayerHealth>();
            if (!root.transform.Find("Player Hurtbox"))
            {
                var box = new GameObject("Player Hurtbox") { layer = LayerMask.NameToLayer("Hurtbox") };
                box.transform.SetParent(root.transform, false);
                var capsule = box.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.height = 1.8f;
                capsule.radius = 0.35f;
                capsule.center = new Vector3(0, 0.9f, 0);
                var hurtbox = box.AddComponent<Hurtbox>();
                Set(hurtbox, "hurtboxType", p => p.intValue = (int)HurtboxType.Player);
                Set(hurtbox, "owner", p => p.objectReferenceValue = root);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static GameObject BuildEnemy(string name, EnemyProfile profile, Vector3 position,
        Transform target, PlayerHealth targetHealth, float scale = 1f)
    {
        var root = new GameObject(name) { layer = LayerMask.NameToLayer("Enemies"), tag = "Enemy" };
        root.transform.position = position;
        var body = root.AddComponent<Rigidbody>();
        body.mass = 50;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        var capsule = root.AddComponent<CapsuleCollider>();
        capsule.height = 2;
        capsule.radius = 0.5f;
        capsule.center = Vector3.up;

        var dummy = root.AddComponent<EnemyDummy>();
        Set(dummy, "despawnDelay", p => p.floatValue = 1.2f);

        var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Body";
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(root.transform, false);
        visual.transform.localPosition = Vector3.up;
        visual.transform.localScale = new Vector3(scale, 1, scale);
        var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Facing";
        Object.DestroyImmediate(face.GetComponent<Collider>());
        face.transform.SetParent(root.transform, false);
        face.transform.localPosition = new Vector3(0, 1.5f, 0.45f * scale);
        face.transform.localScale = Vector3.one * 0.3f;

        var hurt = new GameObject("Hurtbox") { layer = LayerMask.NameToLayer("Hurtbox") };
        hurt.transform.SetParent(root.transform, false);
        var hurtShape = hurt.AddComponent<CapsuleCollider>();
        hurtShape.isTrigger = true;
        hurtShape.height = 2;
        hurtShape.radius = 0.55f * scale;
        hurtShape.center = Vector3.up;
        var hurtbox = hurt.AddComponent<Hurtbox>();
        Set(hurtbox, "owner", p => p.objectReferenceValue = root);
        Set(hurtbox, "hurtboxType", p => p.intValue = (int)HurtboxType.Enemy);

        var blade = new GameObject("Hitbox");
        blade.transform.SetParent(root.transform, false);
        var hitbox = blade.AddComponent<Hitbox>();
        Set(hitbox, "layerMask", p => p.intValue = LayerMask.GetMask("Hurtbox"));
        Set(hitbox, "hurtboxMask", p => p.intValue = (int)HurtboxMask.Player);

        var controller = root.AddComponent<EnemyController>();
        Set(controller, "profile", p => p.objectReferenceValue = profile);
        Set(controller, "hitbox", p => p.objectReferenceValue = hitbox);
        Set(controller, "target", p => p.objectReferenceValue = target);
        Set(controller, "targetHealth", p => p.objectReferenceValue = targetHealth);

        var telegraph = root.AddComponent<EnemyTelegraph>();
        Set(telegraph, "enemy", p => p.objectReferenceValue = controller);
        Set(telegraph, "renderers", p =>
        {
            p.arraySize = 2;
            p.GetArrayElementAtIndex(0).objectReferenceValue = visual.GetComponent<Renderer>();
            p.GetArrayElementAtIndex(1).objectReferenceValue = face.GetComponent<Renderer>();
        });
        return root;
    }

    [MenuItem("Tools/Combat/Build Enemy Arena")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var (grunt, brute) = EnsureProfiles();
        EquipPlayerPrefab();

        // Only this tool's own output is replaced.
        AssetDatabase.DeleteAsset(ArenaScene);
        AssetDatabase.DeleteAsset(NavMeshAsset);
        AssetDatabase.CopyAsset(SourceScene, ArenaScene);
        var scene = EditorSceneManager.OpenScene(ArenaScene, OpenSceneMode.Single);

        var player = Object.FindFirstObjectByType<PlayerManager>();
        if (!player)
        {
            Debug.LogError("EnemyArenaSetup: no PlayerManager in " + SourceScene);
            return;
        }
        var origin = player.transform.position;
        var forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, forward);

        // Cover between the player and the first enemy so pursuit has to route around it.
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Arena Wall";
        wall.transform.position = origin + forward * 5.5f + right * 1.5f + Vector3.up * 1.5f;
        wall.transform.rotation = Quaternion.LookRotation(forward);
        wall.transform.localScale = new Vector3(5, 3, 0.6f);

        // Bake without the player or existing characters so they leave no holes in the mesh.
        player.gameObject.SetActive(false);
        var surfaceObject = new GameObject("Arena NavMesh");
        var surface = surfaceObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~LayerMask.GetMask("Enemies", "Hurtbox");
        surface.BuildNavMesh();
        if (surface.navMeshData) AssetDatabase.CreateAsset(surface.navMeshData, NavMeshAsset);
        player.gameObject.SetActive(true);

        var health = player.GetComponent<PlayerHealth>();
        var gruntObject = BuildEnemy("Grunt", grunt, origin + forward * 9 + right * 3, player.transform, health);
        var bruteObject = BuildEnemy("Brute", brute, origin + forward * 11 - right * 4, player.transform, health, 1.3f);
        gruntObject.transform.rotation = Quaternion.LookRotation(-forward);
        bruteObject.transform.rotation = Quaternion.LookRotation(-forward);

        var practice = GameObject.Find("Enemy");
        var targets = new System.Collections.Generic.List<EnemyDummy>();
        if (practice && practice.TryGetComponent<EnemyDummy>(out var dummy)) targets.Add(dummy);
        targets.Add(gruntObject.GetComponent<EnemyDummy>());
        targets.Add(bruteObject.GetComponent<EnemyDummy>());

        var encounter = new GameObject("Encounter");
        var controller = encounter.AddComponent<EncounterController>();
        Set(controller, "player", p => p.objectReferenceValue = player);
        Set(controller, "targets", p =>
        {
            p.arraySize = targets.Count;
            for (int i = 0; i < targets.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
        });
        var hud = encounter.AddComponent<EncounterHud>();
        Set(hud, "encounter", p => p.objectReferenceValue = controller);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Enemy arena built: open " + ArenaScene + " and press Play. R resets the fight.");
    }
}
