const string path = "Assets/Dugout/Resources/DugoutKorean.fontsettings";
var font = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(path);
if (font == null)
{
    font = UnityEngine.Font.CreateDynamicFontFromOSFont("Malgun Gothic", 20);
    UnityEditor.AssetDatabase.CreateAsset(font, path);
}
foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Dugout/Prefabs/Canvas" }))
{
    var prefabPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
    var root = UnityEditor.PrefabUtility.LoadPrefabContents(prefabPath);
    try
    {
        foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) text.font = font;
        foreach (var provider in root.GetComponentsInChildren<Dugout.CanvasFont>(true)) provider.fallbackFont = font;
        UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
    }
    finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); }
}
var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
foreach (var text in app.GetComponentsInChildren<UnityEngine.UI.Text>(true)) { text.font = font; UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(text); }
foreach (var provider in app.GetComponentsInChildren<Dugout.CanvasFont>(true)) provider.fallbackFont = font;
UnityEditor.AssetDatabase.SaveAssets();
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(app.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(app.gameObject.scene);
return new { path = UnityEditor.AssetDatabase.GetAssetPath(font), dynamic = font.dynamic, names = font.fontNames, embedded = font.material.mainTexture != null };
