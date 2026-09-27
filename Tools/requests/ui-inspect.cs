var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var buttons = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList();
return new { screen = new[] { UnityEngine.Screen.width, UnityEngine.Screen.height }, page = app.CurrentPage, buttons = buttons.ConvertAll(b => new { name = b.name, text = b.text, enabled = b.enabledInHierarchy, x = b.worldBound.x, y = b.worldBound.y, w = b.worldBound.width, h = b.worldBound.height }) };
