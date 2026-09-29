var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var font = UnityEngine.Font.CreateDynamicFontFromOSFont("Malgun Gothic", 20);
foreach (var label in app.GetComponentsInChildren<UnityEngine.UI.Text>(true))
{
    label.font = font;
    label.SetAllDirty();
}
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
UnityEditor.SceneView.RepaintAll();
var first = app.transform.Find("Sidebar/Brand").GetComponent<UnityEngine.UI.Text>();
return new { name = font.name, vertices = first.cachedTextGenerator.vertexCount, texture = font.material.mainTexture.name, flags = font.hideFlags.ToString() };
