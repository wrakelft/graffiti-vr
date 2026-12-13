using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

[InitializeOnLoad]
internal static class RestoreUnitySampleAssets
{
    const string Manifest = "Assets/GraffitiVR/Editor/UnitySampleAssets.txt";

    static RestoreUnitySampleAssets() => EditorApplication.delayCall += Restore;

    [MenuItem("Graffiti VR/Restore Unity Sample Assets")]
    static void Restore()
    {
        var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        var manifest = Path.Combine(root, Manifest);
        if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(manifest))
            return;

        var packages = PackageInfo.GetAllRegisteredPackages().ToDictionary(package => package.name);
        bool changed = false;
        foreach (var row in File.ReadLines(manifest))
        {
            if (string.IsNullOrWhiteSpace(row))
                continue;
            var fields = row.Split('|');
            var destination = Path.GetFullPath(Path.Combine(root, fields[2]));
            if (File.Exists(destination))
                continue;
            if (!packages.TryGetValue(fields[0], out var package))
            {
                Debug.LogWarning($"Unity sample asset requires the {fields[0]} package.");
                continue;
            }
            var source = Path.Combine(package.resolvedPath, "Samples~", fields[1]);
            if (!File.Exists(source) || !File.Exists(source + ".meta"))
            {
                Debug.LogWarning($"Unity sample asset was not found in {package.name}: {fields[1]}");
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            if (!File.Exists(destination + ".meta"))
                File.Copy(source + ".meta", destination + ".meta");
            File.Copy(source, destination);
            changed = true;
        }

        if (changed)
            AssetDatabase.Refresh();
    }
}
