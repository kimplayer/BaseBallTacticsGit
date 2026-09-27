var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app.Battle == null || app.Battle.phase != Dugout.BattlePhase.Planning) throw new System.InvalidOperationException("A planning-phase match is required for this validation.");
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var wait = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text == "미지정 선수 대기");
if (wait == null) throw new System.InvalidOperationException("Wait button was not found.");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = wait; wait.SendEvent(e); }
var execute = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text.StartsWith("명령 일괄 실행"));
if (execute == null) throw new System.InvalidOperationException("Execute button was not found.");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = execute; execute.SendEvent(e); }
return new { phase = app.Battle.phase.ToString(), round = app.Battle.round, plans = app.Battle.plans.Count };
