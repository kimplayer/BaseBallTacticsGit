using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Dugout.Editor
{
    public static class DugoutConnection
    {
        // A one-shot request reconnects scene-authoring verification after a local bridge restart/reload.
        [InitializeOnLoadMethod]
        static void ResumeRequestedConnection()
        {
            if (!File.Exists("Temp/dugout-reconnect.request")) return;
            EditorApplication.delayCall += Connect;
        }

        [MenuItem("Dugout/Connect Local MCP")]
        public static async void Connect()
        {
            try
            {
                var locator = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MCPForUnity.Editor.Services.MCPServiceLocator")).FirstOrDefault(t => t != null);
                if (locator == null) { Debug.LogWarning("Unity MCP package is unavailable."); return; }
                var manager = locator.GetProperty("TransportManager", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                var method = manager.GetType().GetMethod("StartAsync");
                var mode = Enum.Parse(method.GetParameters()[0].ParameterType, "Http");
                bool connected = await (Task<bool>)method.Invoke(manager, new[] { mode });
                if (connected && File.Exists("Temp/dugout-reconnect.request")) File.Delete("Temp/dugout-reconnect.request");
                Debug.Log("Dugout local MCP connection: " + connected);
            }
            catch (Exception ex) { Debug.LogWarning("Dugout MCP connection: " + ex.Message); }
        }
    }
}
