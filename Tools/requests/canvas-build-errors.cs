var report=UnityEditor.Build.Reporting.BuildReport.GetLatestReport();
return System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(System.Linq.Enumerable.SelectMany(report.steps,s=>s.messages),m=>m.type==UnityEngine.LogType.Error || m.type==UnityEngine.LogType.Exception || m.type==UnityEngine.LogType.Assert),m=>m.content));
