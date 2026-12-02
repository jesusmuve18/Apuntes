using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Totem.EditorTools
{
    /// <summary>
    /// Deja el proyecto listo al abrirlo por primera vez: crea la escena (vacía: el tótem se monta
    /// solo al darle a Play), la añade a la build y ajusta la ventana para la pantalla vertical.
    /// También está en el menú Totem.
    /// </summary>
    [InitializeOnLoad]
    public static class TotemSetup
    {
        private const string ScenePath = "Assets/Totem/Totem.unity";

        static TotemSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath)) Prepare(false);
            };
        }

        [MenuItem("Totem/Preparar escena y ajustes")]
        public static void PrepareFromMenu()
        {
            Prepare(true);
        }

        /// <summary>
        /// Para la línea de órdenes (<c>-batchmode -executeMethod Totem.EditorTools.TotemSetup.PrepareBatch</c>):
        /// en modo batch no llega a ejecutarse el <c>delayCall</c> del constructor.
        /// </summary>
        public static void PrepareBatch()
        {
            Prepare(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Prepara el proyecto y genera el ejecutable de Windows en <c>Build/Totem.exe</c>
        /// (<c>-executeMethod Totem.EditorTools.TotemSetup.BuildWindows</c>).
        /// </summary>
        [MenuItem("Totem/Generar ejecutable de Windows")]
        public static void BuildWindows()
        {
            Prepare(false);
            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new[] { ScenePath };
            options.locationPathName = "Build/Totem.exe";
            options.target = BuildTarget.StandaloneWindows64;
            options.options = BuildOptions.None;
            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Totem] Build: " + report.summary.result + ", " + report.summary.totalErrors + " errores, " + report.summary.totalSize / (1024 * 1024) + " MB");
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>
        /// El plugin de Ultraleap (7.x) lee en tiempo de ejecución <c>Resources/Ultraleap Settings</c>;
        /// el editor lo crea la primera vez que se pide <c>UltraleapSettings.Instance</c>, pero en una
        /// build hecha por línea de órdenes nadie lo ha pedido y el plugin falla al conectar. Se pide aquí
        /// por reflexión, así el proyecto sigue compilando sin el plugin.
        /// </summary>
        private static void EnsureUltraleapSettings()
        {
            foreach (System.Reflection.Assembly asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                System.Type type = asm.GetType("Leap.UltraleapSettings", false);
                if (type == null) continue;
                System.Reflection.PropertyInfo instance = type.GetProperty("Instance",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (instance != null && instance.GetValue(null, null) != null)
                {
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Totem] Ajustes de Ultraleap listos (Assets/Resources/Ultraleap Settings.asset)");
                }
                return;
            }
        }

        private static void Prepare(bool verbose)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }
            else if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EnsureUltraleapSettings();

            PlayerSettings.productName = "Totem ETSIIT";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;

            if (verbose)
            {
                EditorUtility.DisplayDialog("Tótem",
                    "Escena creada en " + ScenePath + " y añadida a la build.\n\n" +
                    "En la ventana Game elige una resolución vertical (por ejemplo 1080x1920) para verlo como en el tótem.",
                    "Vale");
            }
            Debug.Log("[Totem] Proyecto preparado: escena " + ScenePath);
        }
    }
}
