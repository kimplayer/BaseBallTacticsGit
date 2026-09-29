var app = UnityEngine.Object.FindFirstObjectByType<Dugout.DugoutApp>();
if (app.Battle.phase != Dugout.BattlePhase.Replacement) throw new System.InvalidOperationException("An emergency replacement is required.");
var bench = app.Battle.friendlies.Find(u => u.IsBench);
var root = app.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
var button = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root).ToList().Find(b => b.text.StartsWith(bench.Name + " / "));
if (button == null) throw new System.InvalidOperationException("Replacement choice is missing.");
using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); }
if (!bench.IsField || bench.readyRound <= app.Battle.round) throw new System.InvalidOperationException("Replacement readiness was not applied.");
return new { replaced = bench.Name, readyRound = bench.readyRound, phase = app.Battle.phase.ToString() };
