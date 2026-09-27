var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var actor = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.name == "friendly-slot-0");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = actor; actor.SendEvent(e); }
var skill = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text.StartsWith("안타"));
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = skill; skill.SendEvent(e); }
var target = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.name == "enemy-slot-0");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = target; target.SendEvent(e); }
return new { plans = app.Battle.plans.Count, reserved = Dugout.BattleEngine.ReservedAp(app.Battle), skill = app.Battle.plans.Count > 0 ? app.Battle.plans[0].skill.ToString() : "none" };
