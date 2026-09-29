if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play Mode first.");
var font = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Font>("Assets/Dugout/Fonts/NanumGothic-Regular.ttf");
if (font == null) throw new System.InvalidOperationException("Bundled font has not imported.");
System.Action<UnityEngine.GameObject> fonts = delegate(UnityEngine.GameObject root) {
    foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) {
        if (text.font != null && text.font.name != "DugoutKorean" && text.font.name != "Malgun Gothic" && text.font.name != "LegacyRuntime" && text.font.name != "Dugout OS Font (transient)") continue;
        text.font = font; UnityEditor.EditorUtility.SetDirty(text);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(text)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(text);
    }
    foreach (var provider in root.GetComponentsInChildren<Dugout.CanvasFont>(true)) {
        if (provider.fallbackFont != null && provider.fallbackFont.name != "DugoutKorean") continue;
        provider.fallbackFont = font; UnityEditor.EditorUtility.SetDirty(provider);
        if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(provider)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(provider);
    }
};
string folder = "Assets/Dugout/Prefabs/Canvas/";
foreach (string name in new[] { "ActionCard", "PlayerCard", "InfoCard", "OrderCard", "FriendlySlot", "EnemySlot", "DugoutCanvas" }) {
    string path = folder + name + ".prefab";
    var root = UnityEditor.PrefabUtility.LoadPrefabContents(path);
    try {
        fonts(root);
        if (name == "ActionCard" || name == "OrderCard") {
            var layout = root.GetComponent<UnityEngine.UI.LayoutElement>();
            if (layout.preferredHeight == 184 || layout.preferredHeight == 148) {
                layout.minHeight = layout.preferredHeight = 200;
                var rect = (UnityEngine.RectTransform)root.transform; rect.sizeDelta = new UnityEngine.Vector2(rect.sizeDelta.x, 200);
            }
        }
        var slot = root.GetComponent<Dugout.CanvasSlot>();
        if (slot != null) {
            var texts = new[] { slot.playerName, slot.position, slot.health, slot.status };
            var mins = new[] { new UnityEngine.Vector2(.04f,.62f), new UnityEngine.Vector2(.68f,.62f), new UnityEngine.Vector2(.04f,.33f), new UnityEngine.Vector2(.04f,.06f) };
            var maxs = new[] { new UnityEngine.Vector2(.66f,.98f), new UnityEngine.Vector2(.96f,.98f), new UnityEngine.Vector2(.96f,.63f), new UnityEngine.Vector2(.96f,.34f) };
            int[] sizes = { 16, 12, 12, 10 };
            for (int i=0;i<texts.Length;i++) { var rect=texts[i].rectTransform; rect.anchorMin=mins[i]; rect.anchorMax=maxs[i]; rect.offsetMin=rect.offsetMax=UnityEngine.Vector2.zero; texts[i].fontSize=sizes[i]; }
            var fill=slot.healthFill.rectTransform; fill.anchorMin=new UnityEngine.Vector2(.04f,.01f); fill.anchorMax=new UnityEngine.Vector2(.96f,.045f); fill.offsetMin=fill.offsetMax=UnityEngine.Vector2.zero;
        }
        UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path);
    } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); }
}
var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
fonts(app.gameObject);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(app.gameObject.scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(app.gameObject.scene);
UnityEditor.AssetDatabase.SaveAssets();
UnityEngine.Canvas.ForceUpdateCanvases(); UnityEditor.SceneView.RepaintAll();
return new { font = font.name, scene = app.gameObject.scene.path, pages = app.pages.Length, slots = app.battleView.slots.Length };
