using UnityEditor;
using MCPForUnity.Editor.Services;
using UnityEngine;

namespace Perimeter.Editor
{
    [InitializeOnLoad]
    public static class PerimeterMCPBridgeAutoStart
    {
        static PerimeterMCPBridgeAutoStart()
        {
            EditorPrefs.SetBool("MCPForUnity.AutoStartOnLoad", true);
            EditorApplication.delayCall += async () =>
            {
                try
                {
                    Debug.Log("[PerimeterMCPBridgeAutoStart] Attempting auto-connect to MCP server...");
                    bool started = await MCPServiceLocator.Bridge.StartAsync();
                    Debug.Log($"[PerimeterMCPBridgeAutoStart] MCP Bridge StartAsync result: {started}");
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[PerimeterMCPBridgeAutoStart] Exception during bridge connect: {ex.Message}");
                }
            };
        }
    }
}
