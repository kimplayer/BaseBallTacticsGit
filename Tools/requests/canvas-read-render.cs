var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var bg = app.transform.Find("Background").GetComponent<UnityEngine.UI.Image>();
var mesh = bg.canvasRenderer.GetMesh();
var result = new { vertices = mesh == null ? 0 : mesh.vertexCount, depth = bg.depth, canvasColor = bg.canvasRenderer.GetColor().ToString(), corners = mesh == null ? "none" : mesh.bounds.ToString(), globalUi = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(typeof(UnityEngine.Canvas).GetProperties(), p => p.GetMethod != null && p.GetMethod.IsStatic), p => p.Name)) };
if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
return result;
