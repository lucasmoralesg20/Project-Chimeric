using System.IO;
using MCPForUnity.Editor.Constants;
using MCPForUnity.Editor.Services;
using UnityEditor;
using UnityEngine;

namespace MCPForUnity.Editor
{
    /// <summary>Keeps this project's approved local bridge connected after Editor reloads.</summary>
    [InitializeOnLoad]
    internal static class SoteriaAutoConnect
    {
        static SoteriaAutoConnect()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            string uvx = Path.Combine(projectRoot ?? string.Empty, "Tools", "UnityMCP", "uvx.exe");
            EditorPrefs.SetBool(EditorPrefKeys.UseHttpTransport, true);
            EditorPrefs.SetString(EditorPrefKeys.HttpBaseUrl, "http://127.0.0.1:8080");
            EditorPrefs.SetBool(EditorPrefKeys.AutoStartOnLoad, true);
            EditorPrefs.SetBool(EditorPrefKeys.HttpServerLaunchConfirmed, true);
            EditorPrefs.SetBool(EditorPrefKeys.TelemetryDisabled, true);
            if (File.Exists(uvx)) EditorPrefs.SetString(EditorPrefKeys.UvxPathOverride, uvx);
            EditorApplication.delayCall += Connect;
        }

        static async void Connect()
        {
            if (!MCPServiceLocator.Server.IsLocalHttpServerReachable())
                MCPServiceLocator.Server.StartLocalHttpServer(quiet: true);
            await MCPServiceLocator.Bridge.StartAsync();
        }
    }
}
