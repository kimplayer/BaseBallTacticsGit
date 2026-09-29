var app = UnityEngine.Object.FindFirstObjectByType<Dugout.CanvasApp>();
var text = app.transform.Find("Sidebar/Brand").GetComponent<UnityEngine.UI.Text>();
var font = text.font;
font.RequestCharactersInTexture("DH", text.fontSize, text.fontStyle);
text.SetAllDirty();
UnityEngine.Canvas.ForceUpdateCanvases();
var mesh = text.canvasRenderer.GetMesh();
return new { material = text.material.shader.name, texture = text.mainTexture == null ? "null" : text.mainTexture.name, fontMaterial = font.material.shader.name, mesh = mesh.vertexCount, uv = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(mesh.uv, u => u.ToString())), charCount = text.cachedTextGenerator.characterCount, culled = text.canvasRenderer.cull, depth = text.depth, color = text.canvasRenderer.GetColor().ToString(), rect = text.rectTransform.rect.ToString(), fontSize = text.fontSize };
