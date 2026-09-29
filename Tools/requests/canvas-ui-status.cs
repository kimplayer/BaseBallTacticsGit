var app=UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var b=app.Battle;
return new { playing=UnityEngine.Application.isPlaying, round=b==null?0:b.round, phase=b==null?"none":b.phase.ToString(), ap=b==null?0:b.ap, field=b==null?0:System.Linq.Enumerable.Count(b.friendlies,u=>u.IsField), modal=app.modal.gameObject.activeSelf, modalTitle=app.modal.title.text, font=app.resources.font.name, vertices=app.resources.canvasRenderer.GetMesh().vertexCount };
