using System;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DrMole.Editor
{
    // Assigns the Dr. Mole launcher icon before every build so PICO and Quest APKs never ship Unity's default.
    public sealed class AppIconBuildCheck : IPreprocessBuildWithReport
    {
        public const string IconPath = "Assets/DrMole/Art/AppIcon/AppIcon.png";

        public int callbackOrder => -20;

        public void OnPreprocessBuild(BuildReport report) => Apply();

        [MenuItem("DrMole/Build/Apply app icon")]
        public static void Apply()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) throw new BuildFailedException($"App icon missing at {IconPath}.");

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            var android = NamedBuildTarget.Android;
            foreach (var kind in new[] { AndroidPlatformIconKind.Legacy, AndroidPlatformIconKind.Round })
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var slot in icons) slot.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
