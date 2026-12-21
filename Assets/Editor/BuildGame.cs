using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace AsfaltSehir.EditorTools
{
    /// <summary>
    /// Windows build'i: menü "Asfalt Şehir/Build (Windows)" ya da
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod AsfaltSehir.EditorTools.BuildGame.Windows [-buildOut &lt;klasör&gt;]
    /// Çıktı varsayılan: &lt;proje&gt;/Builds/Windows/AsfaltSehir.exe.
    /// Build öncesi grafik ayarları düzeltilir: malzemeler koddan kurulduğu için (sahnede hiçbiri yok) Unity'nin otomatik ayıklaması
    /// sis varyantlarını ve Shader.Find ile bulunan yerleşik shader'ları build'den atardı.
    /// </summary>
    public static class BuildGame
    {
        // Hidden/Internal-Colored buraya eklenince 6000.6 build'i unity_builtin_extra'yı yazamıyor; Painter kendi GLColored shader'ını kullanır
        static readonly string[] Needed = { "Sprites/Default", "UI/Default" };

        [MenuItem("Asfalt Şehir/Build (Windows)")]
        public static void Windows()
        {
            var args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args, "-buildOut");
            string dir = k >= 0 && k + 1 < args.Length ? args[k + 1] : Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds", "Windows");
            FixGraphics();
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Sehir.unity" },
                locationPathName = Path.Combine(dir, "AsfaltSehir.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var rep = BuildPipeline.BuildPlayer(opt);
            var s = rep.summary;
            Debug.Log($"[AsfaltSehir] BUILD {s.result}: {s.outputPath} · {s.totalSize / 1048576f:F0} MB · {s.totalTime.TotalSeconds:F0} sn · {s.totalErrors} hata, {s.totalWarnings} uyarı");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>Sis: yalnız doğrusal (Bootstrap FogMode.Linear) korunur; gerekli yerleşik shader'lar "her zaman dahil"e eklenir.</summary>
        static void FixGraphics()
        {
            var gs = new SerializedObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset"));
            gs.FindProperty("m_FogStripping").intValue = 1;   // Custom
            gs.FindProperty("m_FogKeepLinear").boolValue = true;
            var inc = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in Needed)
            {
                var sh = Shader.Find(n); if (!sh) { Debug.LogWarning("[AsfaltSehir] shader yok: " + n); continue; }
                bool has = false; for (int i = 0; i < inc.arraySize; i++) if (inc.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                if (!has) { inc.InsertArrayElementAtIndex(inc.arraySize); inc.GetArrayElementAtIndex(inc.arraySize - 1).objectReferenceValue = sh; Debug.Log("[AsfaltSehir] her zaman dahil: " + n); }
            }
            gs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }
}
