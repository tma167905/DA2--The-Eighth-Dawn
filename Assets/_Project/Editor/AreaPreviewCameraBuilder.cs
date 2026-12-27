using SevenDays.Presentation.CameraSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SevenDays.EditorTools
{
    public static class AreaPreviewCameraBuilder
    {
        public static void Add(Scene scene, float radius)
        {
            var rig = new GameObject("Standalone Map Camera");
            SceneManager.MoveGameObjectToScene(rig, scene);
            rig.tag = "EditorOnly";
            var camera = rig.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = radius * 1.08f;
            camera.depth = -10;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = radius * 5f;
            rig.transform.rotation = Quaternion.Euler(58f, 0f, 0f);
            rig.transform.position = Vector3.up * 2f - rig.transform.forward * (radius * 2.5f);
            rig.AddComponent<AudioListener>();
            rig.AddComponent<StandaloneAreaCamera>();
        }
    }
}
