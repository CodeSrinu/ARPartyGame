using ARParty.Core.GameFlow;
using ARParty.Games.BubbleRain;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ARParty.EditorTools
{
    public static class BubbleRainSetup
    {
        private const string ConfigPath = "Assets/_Game/Games/BubbleRain/Data/DefaultBubbleRainConfig.asset";
        private const string BubbleMatPath = "Assets/_Game/Games/BubbleRain/Data/SoapBubbleTemplate.mat";

        [MenuItem("ARParty/Wire Bubble Rain Into Platform Scene")]
        public static void WireIntoPlatformScene()
        {
            var scene = EditorSceneManager.OpenScene(PlatformSceneBuilder.PlatformScenePath, OpenSceneMode.Single);

            BubbleRainConfig config = AssetDatabase.LoadAssetAtPath<BubbleRainConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<BubbleRainConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                AssetDatabase.SaveAssets();
            }
            else
            {
                // Keep Freeze disabled by default per user feedback (global slowdown hurts competitive scrambling).
                config.FreezeChance = 0f;
                config.SpawnRadius = 2.6f;
                config.MinSpawnRadius = 0.7f;
                config.ExtraRadiusPerPlayer = 0.45f;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }

            Material bubbleMat = AssetDatabase.LoadAssetAtPath<Material>(BubbleMatPath);
            Shader soapShader = Shader.Find("ARParty/SoapBubble");
            if (bubbleMat == null && soapShader != null)
            {
                bubbleMat = new Material(soapShader);
                AssetDatabase.CreateAsset(bubbleMat, BubbleMatPath);
                AssetDatabase.SaveAssets();
            }
            else if (bubbleMat != null && soapShader != null && bubbleMat.shader != soapShader)
            {
                bubbleMat.shader = soapShader;
                EditorUtility.SetDirty(bubbleMat);
                AssetDatabase.SaveAssets();
            }

            GameManager gameManager = Object.FindAnyObjectByType<GameManager>();
            if (gameManager == null)
            {
                Debug.LogError("[BubbleRainSetup] GameManager not found in Platform scene.");
                return;
            }

            GameObject miniGamesRoot = GameObject.Find("Platform/MiniGames");
            if (miniGamesRoot == null)
            {
                miniGamesRoot = new GameObject("MiniGames");
            }

            Transform existing = miniGamesRoot.transform.Find("BubbleRain");
            GameObject bubbleRainGo = existing != null ? existing.gameObject : new GameObject("BubbleRain");
            bubbleRainGo.transform.SetParent(miniGamesRoot.transform, false);

            BubbleRainController controller = bubbleRainGo.GetComponent<BubbleRainController>();
            if (controller == null)
            {
                controller = bubbleRainGo.AddComponent<BubbleRainController>();
            }

            Camera mainCam = Camera.main;
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("config").objectReferenceValue = config;
            ctrlSo.FindProperty("targetCamera").objectReferenceValue = mainCam;
            ctrlSo.FindProperty("popupFont").objectReferenceValue = font;
            ctrlSo.FindProperty("bubbleTemplateMaterial").objectReferenceValue = bubbleMat;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            var gmSo = new SerializedObject(gameManager);
            gmSo.FindProperty("activeMiniGameBehaviour").objectReferenceValue = controller;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            var uiController = Object.FindAnyObjectByType<ARParty.Core.UI.PlatformUIController>();
            if (uiController != null)
            {
                var uiSo = new SerializedObject(uiController);
                var shooterProp = uiSo.FindProperty("bubbleShooterBehaviour");
                if (shooterProp != null)
                {
                    shooterProp.objectReferenceValue = controller;
                    uiSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[BubbleRainSetup] Wired BubbleRainController into " + scene.path);
        }
    }
}
