using System.IO;
using System.Linq;
using AlleyDock.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AlleyDock.EditorTools
{
    /// <summary>重新生成场景、绘制材质和玩家设置。只在这些内容需要重建时运行。</summary>
    public static class ProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string FontPath = "Assets/Fonts/NotoSansSC-Medium.ttf";
        private const string MaterialPath = "Assets/Art/Paint.mat";

        [MenuItem("AlleyDock/重新生成场景")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(7, 11, 22, 255);
            camera.orthographic = true;
            camera.orthographicSize = 4.2f;
            camera.transform.position = new Vector3(8f, 0f, -10f);

            Directory.CreateDirectory("Assets/Art");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            var root = new GameObject("GameRoot").AddComponent<GameRoot>();
            var serialized = new SerializedObject(root);
            serialized.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            serialized.FindProperty("paint").objectReferenceValue = material;
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
            var list = serialized.FindProperty("clips");
            list.arraySize = clips.Length;
            for (var i = 0; i < clips.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "AlleyDock";
            PlayerSettings.productName = "AlleyDock";
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            // 不压缩，任何静态文件服务器都能直接打开网页版
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;

            // 键盘读取用的是旧版 Input 接口
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            settings.FindProperty("activeInputHandler").intValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
