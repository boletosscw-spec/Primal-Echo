using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho.Editor
{
    public static class JungleLevelBuilder
    {
        private const string ScenesFolder = "Assets/Escenas/Niveles";
        private const string ParallaxFolder = "Assets/Arte/Sprites/Fondos/BosqueCaricatura/Imagenes/BosqueTres/Capas";
        private const string JungleVersion = "_Bosque_v3";
        private const float JungleCover = 1.25f;
        private const string ParticlesFolder = "Assets/Arte/Sprites/Particulas";
        private const string ParticlesVersion = "_Particulas_v1";
        private const string CameraVersion = "_Camara_v2";
        private static readonly Vector3 CameraOffset = new Vector3(0f, 2.5f, -10f);

        private static readonly (string file, int order, float fx, float fy)[] JungleLayers =
        {
            ("Sky",         -100, 0.00f, 0.00f),
            ("BG_Decor",     -90, 0.10f, 0.03f),
            ("Middle_Decor", -80, 0.25f, 0.05f),
            ("Foreground",   -70, 0.45f, 0.08f),
            ("Ground",       -60, 0.60f, 0.10f),
        };

        /// <summary>Prepara el fondo, las partículas y la cámara de la Base Tecnológica.</summary>
        internal static void PrepararEscenaNivel2(Scene scene)
        {
            var group = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(transform => transform.name == "Fondo_Parallax");
            if (group != null && group.Find(JungleVersion) == null)
                BuildJungleParallax(group);

            var camera = Camera.main;
            if (camera == null) return;
            SetupJungleParticles(camera);
            SetupHollowCamera(camera);
        }

        [MenuItem("Primal Echo/Niveles/Abrir Tutorial", false, 19)]
        public static void Open0() => OpenLevel("Nivel_00_Tutorial");

        [MenuItem("Primal Echo/Niveles/Abrir Nivel 1", false, 20)]
        public static void Open1() => OpenLevel("Nivel_01_Valle_del_Eco");

        [MenuItem("Primal Echo/Niveles/Abrir Nivel 2", false, 21)]
        public static void Open2() => OpenLevel("Nivel_02_Base_Tecnologica");

        private static void OpenLevel(string sceneName)
        {
            string path = $"{ScenesFolder}/{sceneName}.unity";
            if (!File.Exists(path))
            {
                Debug.LogError("No encuentro la escena " + path + ". Usa el comando Construir del nivel.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        // Conserva las capas de cueva y sustituye las capas del bosque de la plantilla.
        private static void BuildJungleParallax(Transform group)
        {
            for (int i = group.childCount - 1; i >= 0; i--)
                if (!group.GetChild(i).name.StartsWith("Cueva_"))
                    Object.DestroyImmediate(group.GetChild(i).gameObject);

            Vector3 cameraPosition = Camera.main != null ? Camera.main.transform.position : group.position;
            int made = 0;
            for (int i = 0; i < JungleLayers.Length; i++)
            {
                var (file, order, fx, fy) = JungleLayers[i];
                var sprite = LoadForestSprite($"{ParallaxFolder}/{file}.png");
                if (sprite == null) continue;
                var go = new GameObject($"Capa_{i + 1}_{file}");
                go.transform.SetParent(group, false);
                go.transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 20f);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = order;
                var backdrop = go.AddComponent<BackdropLayer>();
                backdrop.Configure(fx, fy, false, 0f, false, 0f);

                var serialized = new SerializedObject(backdrop);
                serialized.FindProperty("cover").floatValue = JungleCover;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                made++;
            }

            if (made == JungleLayers.Length)
                new GameObject(JungleVersion).transform.SetParent(group, false);
            EditorUtility.SetDirty(group.gameObject);
            Debug.Log($"[Primal Echo] Fondo parallax ({ParallaxFolder}): {made}/{JungleLayers.Length} capas.");
        }

        private static Sprite LoadForestSprite(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[Primal Echo] Falta " + path);
                return null;
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || ImportadorArteEscenarios.NeedsReimport(importer, path))
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void SetupJungleParticles(Camera camera)
        {
            if (camera.transform.Find(ParticlesVersion) != null) return;
            var glow = ParticleMaterial("Luciernaga");
            var leaf = ParticleMaterial("Hoja");
            var bug = ParticleMaterial("Insecto");
            if (glow == null && leaf == null && bug == null) return;

            if (!camera.TryGetComponent(out JungleParticles particles))
                particles = camera.gameObject.AddComponent<JungleParticles>();
            particles.Configure(glow, leaf, bug);
            new GameObject(ParticlesVersion).transform.SetParent(camera.transform, false);
            EditorUtility.SetDirty(camera.gameObject);
        }

        private static Material ParticleMaterial(string name)
        {
            string texturePath = $"{ParticlesFolder}/{name}.png";
            string materialPath = $"{ParticlesFolder}/Mat_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null) return material;
            if (!File.Exists(texturePath))
            {
                Debug.LogWarning("[Primal Echo] Falta " + texturePath);
                return null;
            }

            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (texture == null || shader == null) return null;
            material = new Material(shader) { mainTexture = texture };
            AssetDatabase.CreateAsset(material, materialPath);
            return material;
        }

        private static void SetupHollowCamera(Camera camera)
        {
            if (camera.transform.Find(CameraVersion) != null || !camera.TryGetComponent(out CameraFollow2D follow)) return;
            var serialized = new SerializedObject(follow);
            serialized.FindProperty("offset").vector3Value = CameraOffset;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            new GameObject(CameraVersion).transform.SetParent(camera.transform, false);
            EditorUtility.SetDirty(follow);
        }
    }
}
