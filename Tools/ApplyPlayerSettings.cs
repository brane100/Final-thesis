using UnityEditor;
using UnityEngine;

public static class ApplyPlayerSettings
{
    public static void Execute()
    {
        PlayerSettings.runInBackground = true;

        const string camDesc = "This app uses the camera to overlay and track a dance reference on your live video.";
        try { PlayerSettings.macOS.cameraUsageDescription = camDesc; }
        catch (System.Exception e) { Debug.LogWarning("[ApplyPlayerSettings] macOS cameraUsageDescription not set: " + e.Message); }
        try { PlayerSettings.iOS.cameraUsageDescription = camDesc; }
        catch { /* not critical on desktop */ }

        Debug.Log("[ApplyPlayerSettings] DONE. runInBackground=" + PlayerSettings.runInBackground);
    }
}
