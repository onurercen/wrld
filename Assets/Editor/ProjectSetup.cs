using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AsfaltSehir.EditorTools
{
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Sehir.unity";

        /// <summary>Ana sahneyi oluşturur ve Build Settings'e ekler. Menü: Asfalt Şehir/Sahneyi Kur</summary>
        [MenuItem("Asfalt Şehir/Sahneyi Kur")]
        public static void CreateScene()
        {
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[AsfaltSehir] Sahne hazır: " + ScenePath);
        }

        /// <summary>JS ile karşılaştırma için hash/noise/rng çıktıları.</summary>
        [MenuItem("Asfalt Şehir/Deterministik Test")]
        public static void DeterminismTest()
        {
            var sb = new System.Text.StringBuilder("[AsfaltSehir] TEST ");
            sb.Append(Hash(3, -7)).Append(' ').Append(Hash(-28, 38)).Append(' ');
            sb.Append(CityMath.Noise(1.3, -2.7).ToString("R")).Append(' ');
            var r = new Rng(5, 9); for (int k = 0; k < 3; k++) sb.Append(r.NextD().ToString("R")).Append(' ');
            sb.Append(City.RiverD(0, 500).ToString("F3")).Append(' ').Append(City.WInfo(0, 7)).Append(' ').Append(City.District(2, 3).ToString("F5"));
            Debug.Log(sb.ToString());
        }
        static string Hash(int i, int j) => CityMath.Hash(i, j).ToString("R");

        public static void BatchSetup() { CreateScene(); DeterminismTest(); }
    }
}
