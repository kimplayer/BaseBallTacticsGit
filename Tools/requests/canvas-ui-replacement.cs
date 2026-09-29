var app=UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var battle=app.Battle;
if (battle.phase!=Dugout.BattlePhase.Replacement) throw new System.InvalidOperationException("Expected replacement phase.");
var incoming=System.Linq.Enumerable.First(battle.friendlies,u=>u.IsBench);
app.modal.list.items[0].primary.onClick.Invoke();
return new { incoming=incoming.Name, field=incoming.IsField, readyRound=incoming.readyRound, currentRound=battle.round, phase=battle.phase.ToString() };
