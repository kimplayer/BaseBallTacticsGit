var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var actor = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.name == "friendly-slot-1");
if (actor == null) throw new System.InvalidOperationException("Expected field player button was not found.");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = actor; actor.SendEvent(e); }
return "Selected field player through the game UI";
