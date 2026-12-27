using SevenDays.Core;
using SevenDays.Data;
using SevenDays.Presentation.Interaction;
using SevenDays.Presentation.Player;
using UnityEditor;
using UnityEngine;

namespace SevenDays.EditorTools
{
    /// <summary>Dựng PlayerConfig + prefab Player greybox (S2.1). Menu: SevenDays/Build/Player Prefab.</summary>
    public static class PlayerPrefabBuilder
    {
        public const string ConfigPath = "Assets/_Project/Data/Config/PlayerConfig.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        [MenuItem("SevenDays/Build/Player Prefab")]
        public static void Build()
        {
            GreyboxMaterials.EnsureAll();
            GreyboxKit.EnsureFolder("Assets/_Project/Data/Config");
            GreyboxKit.EnsureFolder("Assets/_Project/Prefabs/Player");

            var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<PlayerConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.radius = 0.25f; cc.height = 1.0f; cc.center = new Vector3(0, 0.5f, 0);
            cc.stepOffset = 0.3f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;

            // Preserve Casper and his Animator when rebuilding the gameplay prefab.
            var visual = GreyboxKit.Child("VisualRoot", root.transform);
            var casper = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/CHAR_Casper.prefab");
            if (casper != null)
                PrefabUtility.InstantiatePrefab(casper, visual.transform);
            else
            {
            GreyboxKit.Primitive(PrimitiveType.Capsule, "Body_Placeholder", visual.transform, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.5f), "MAT_LightBlue", collider: false);
            GreyboxKit.Primitive(PrimitiveType.Cube, "Facing_Placeholder", visual.transform, new Vector3(0, 0.7f, 0.25f), new Vector3(0.15f, 0.15f, 0.2f), "MAT_Interact", collider: false);

            }
            GreyboxKit.Child("CollisionRoot", root.transform); // chỗ dành cho collider phụ; CharacterController nằm ở root

            var gameplay = GreyboxKit.Child("GameplayRoot", root.transform);
            var anchors = GreyboxKit.Child("Anchors", root.transform);
            var camTarget = GreyboxKit.Child("CameraTarget", anchors.transform, new Vector3(0, 1.0f, 0));
            var interactOrigin = GreyboxKit.Child("InteractOrigin", anchors.transform, new Vector3(0, 0.5f, 0));

            var pc = gameplay.AddComponent<PlayerController>();
            GreyboxKit.SetRef(pc, "body", cc);
            GreyboxKit.SetRef(pc, "config", config);
            GreyboxKit.SetRef(pc, "visualRoot", visual);

            var sensor = gameplay.AddComponent<InteractionSensor>();
            GreyboxKit.SetRef(sensor, "config", config);
            GreyboxKit.SetRef(sensor, "origin", interactOrigin.transform);
            GreyboxKit.SetRef(sensor, "facing", root.transform);

            GreyboxKit.SetLayerRecursive(root, GameLayers.Player);
            camTarget.layer = LayerMask.NameToLayer(GameLayers.Anchor);
            interactOrigin.layer = LayerMask.NameToLayer(GameLayers.Anchor);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[SevenDays] Đã dựng " + PrefabPath);
        }
    }
}
