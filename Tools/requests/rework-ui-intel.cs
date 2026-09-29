var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var scroll = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.ScrollView>(root, "battle-intel-scroll");
if (scroll == null) throw new System.InvalidOperationException("Enemy intelligence scroll view is missing.");
var intents = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(scroll, null, "intent").ToList();
if (intents.Count != app.Battle.enemyPlans.Count) throw new System.InvalidOperationException("An enemy intent is missing from the UI.");
scroll.ScrollTo(intents[intents.Count - 1]);
return new { intents = intents.Count, viewport = scroll.contentViewport.worldBound.height, content = scroll.contentContainer.worldBound.height, scrollable = scroll.verticalScroller.highValue > 0 };
