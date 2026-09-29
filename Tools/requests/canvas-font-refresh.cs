var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var texts = app.GetComponentsInChildren<UnityEngine.UI.Text>(true);
foreach (var t in texts) if (t.font != null) t.font.RequestCharactersInTexture(t.text, t.fontSize, t.fontStyle);
foreach (var t in texts) { t.FontTextureChanged(); t.SetAllDirty(); }
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
UnityEditor.SceneView.RepaintAll();
return texts.Length;
