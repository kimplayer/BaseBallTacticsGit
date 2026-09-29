if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play Mode first.");
var app=UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
Dugout.Editor.CanvasAppInspector.Preview(app,Dugout.ClubPage.Home);
foreach (var component in app.GetComponents<UnityEngine.Component>()) UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(component,component is Dugout.CanvasApp);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(app.gameObject.scene);
return new { playing=false, scene=app.gameObject.scene.path, canvas=app.name, pages=app.pages.Length, buttons=app.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length, activeLegacy=UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>()!=null };
