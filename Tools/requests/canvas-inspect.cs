var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
UnityEngine.Canvas.ForceUpdateCanvases();
var canvas = app.GetComponent<UnityEngine.Canvas>();
var rect = app.GetComponent<UnityEngine.RectTransform>();
var window = UnityEditor.SceneView.lastActiveSceneView;
return new { active = app.gameObject.activeInHierarchy, enabled = canvas.enabled, mode = canvas.renderMode.ToString(), rect = rect.rect.ToString(), position = rect.position.ToString(), scale = rect.localScale.ToString(), hidden = UnityEditor.SceneVisibilityManager.instance.IsHidden(app.gameObject), sceneSize = window.size, scenePivot = window.pivot.ToString(), sceneCamera = window.camera.transform.position.ToString(), layers = window.camera.cullingMask, texts = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(app.GetComponentsInChildren<UnityEngine.UI.Text>(), t => new { text = t.text, font = t.font == null ? "missing" : t.font.name, bounds = t.rectTransform.rect.ToString() }), 5)) };
