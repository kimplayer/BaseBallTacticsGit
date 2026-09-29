Dugout.Editor.CanvasSceneBuilder.Install();
var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
return new { installed = app != null, playing = UnityEditor.EditorApplication.isPlaying, scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path, canvas = app.name, pages = app.pages.Length, buttons = app.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length, slots = app.battleView.slots.Length };
