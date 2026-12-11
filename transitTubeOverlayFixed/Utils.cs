using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace TransitTubeOverlay
{
    internal class Utils
    {
        private static string MyModPath => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        public static void RegisterEmbeddedIcon(string resourceName, string iconKey)
        {
            if (Assets.Sprites.ContainsKey(iconKey))
                return;

            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    Debug.LogError($"[TransitTubeOverlay] Resource not found: {resourceName}");
                    return;
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);

                    byte[] data = ms.ToArray();
                    if (data.Length == 0)
                    {
                        Debug.LogError("[TransitTubeOverlay] Image data is null or empty.");
                        return;
                    }

                    Texture2D tex = new Texture2D(256, 256);
                    bool loaded = UnityEngine.ImageConversion.LoadImage(tex, data);
                    if (!loaded)
                    {
                        Debug.LogError("[TransitTubeOverlay] Failed to load image from data.");
                        UnityEngine.Object.Destroy(tex);
                        return;
                    }

                    Sprite sprite = Sprite.Create(
                        tex,
                        new Rect(0, 0, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f
                    );

                    Assets.Sprites.Add(iconKey, sprite);
                    Debug.Log($"[TransitTubeOverlay] Custom sprite registered as '{iconKey}'.");
                }
            }
        }

        public static bool IsModLoaded(string modName)
        {
            return AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == modName);
        }

        public static void InitLocalization(Type stringsType)
        {

            Localization.RegisterForTranslation(stringsType);
            var locale_code = Localization.GetLocale()?.Code;
            if (string.IsNullOrEmpty(locale_code))
                locale_code = Localization.GetCurrentLanguageCode();
            if (!string.IsNullOrEmpty(locale_code))
            {
                locale_code = locale_code.Split('_')[0];
                try
                {
                    string lang_file = Path.Combine(MyModPath, "translations", locale_code + ".po");
                    if (File.Exists(lang_file))
                    {
                        Localization.OverloadStrings(Localization.LoadStringsFile(lang_file, false));
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarningFormat(
                        "[TransitTubeOverlay] Failed to load localization: {0}", exception);
                }
            }
        }

    }
}
