using System;
using System.IO;
using UnityEditor;

public static class BuildWindowsClient
{
    public static void Build()
    {
        string outputDir = Environment.GetEnvironmentVariable("ACE_SQUARED_BUILD_DIR");
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            outputDir = Path.Combine(Directory.GetCurrentDirectory(), "..", "AceSquaredBuild_Client");
        }

        Directory.CreateDirectory(outputDir);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = Path.Combine(outputDir, "AceSquaredClient.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildPipeline.BuildPlayer(options);
    }
}
