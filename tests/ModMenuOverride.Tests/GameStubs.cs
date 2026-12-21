global using UnityEngine;
global using Xunit;
using System.Reflection;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class HarmonyPatch : Attribute
    {
        internal HarmonyPatch(Type type, string method)
        {
        }

        internal HarmonyPatch(Type type, string method, params Type[] argumentTypes)
        {
        }
    }

    public sealed class Harmony
    {
        internal static bool PatchesApplied;
    }

    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name)
        {
            return type.GetField(name, BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic);
        }

        internal static MethodInfo Method(Type type, string name)
        {
            return type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }
}

namespace KMod
{
    [Flags]
    public enum Content
    {
        DLL = 1,
        Strings = 2
    }

    public class UserMod2
    {
        public Mod mod;

        public virtual void OnLoad(HarmonyLib.Harmony harmony)
        {
            HarmonyLib.Harmony.PatchesApplied = true;
        }
    }

    public struct Label
    {
        public enum DistributionPlatform
        {
            Local,
            Steam,
            Epic,
            Rail,
            Dev
        }

        public DistributionPlatform distribution_platform;
    }

    public sealed class Mod
    {
        public Label label;
        public bool enabled;
        public bool is_subscribed;
        public string staticID;
        public string title;
        public string description;
        public Content loaded_content;
        public Action OnLoad;
        public bool IsLocal { get; set; }
        public bool IsDev { get; set; }
        public bool EnabledForActiveDlc { get; set; } = true;

        public bool IsEnabledForActiveDlc()
        {
            bool result = EnabledForActiveDlc;
            if (HarmonyLib.Harmony.PatchesApplied)
                ModMenuOverride.EnabledModPatch.Postfix(this, ref result);
            return result;
        }

        public void Load(Content content)
        {
            content &= ~loaded_content;
            if ((content & Content.DLL) != 0)
                OnLoad?.Invoke();
            loaded_content |= content;
        }
    }

    public sealed class Manager
    {
        public System.Collections.Generic.List<Mod> mods;
        internal readonly List<Mod> LoadErrors = new();
        internal static readonly List<(string Title, string Text, Action Confirm)> Dialogs = new();
        internal bool SaveSucceeds = true;
        internal List<Mod> SavedOrder;

        public void Load(Content content)
        {
            foreach (Mod mod in mods)
            {
                if (mod.IsEnabledForActiveDlc())
                    mod.Load(content);
            }
            foreach (Mod mod in mods)
            {
                if (mod.IsEnabledForActiveDlc() && (mod.loaded_content & content) != content)
                    LoadErrors.Add(mod);
            }
        }

        public static void Dialog(UnityEngine.GameObject parent, string title = null,
            string text = null, string confirm_text = null, Action on_confirm = null,
            string cancel_text = null)
        {
            Dialogs.Add((title, text, on_confirm));
        }

        public void Reinsert(int source_index, int target_index, bool move_to_end, object caller)
        {
            Mod item = mods[source_index];
            mods.RemoveAt(source_index);
            if (source_index > target_index)
                target_index++;
            mods.Insert(target_index, item);
        }

        public void Update(object change_source)
        {
        }

        public bool Save()
        {
            if (SaveSucceeds)
                SavedOrder = new List<Mod>(mods);
            return SaveSucceeds;
        }
    }
}

namespace PeterHan.PLib.Core
{
    public static class PUtil
    {
        public static void InitLibrary(bool log)
        {
        }
    }
}

public sealed class HierarchyReferences
{
    internal readonly Dictionary<string, object> References = new();

    public T GetReference<T>(string name) => (T)References[name];
}

public sealed class ModsScreen
{
    internal struct DisplayedMod
    {
        public UnityEngine.Transform rect_transform;
        public int mod_index;
    }

    private readonly List<DisplayedMod> displayedMods = new();
    internal UnityEngine.Transform entryParent;
    internal int BuildCount;
    internal int ToggleAllUpdateCount;
    internal readonly List<KMod.Mod> DisplayedMods = new();
    internal readonly List<HierarchyReferences> DisplayedRows = new();
    internal bool AnyDisplayedModDisabled;

    private void RebuildDisplay(object change_source)
    {
        if (change_source != this)
            BuildDisplay();
    }

    private void BuildDisplay()
    {
        BuildCount++;
        DisplayedMods.Clear();
        DisplayedRows.Clear();
        displayedMods.Clear();
        if (Global.Instance?.modManager?.mods == null)
            return;
        for (int index = 0; index < Global.Instance.modManager.mods.Count; index++)
        {
            KMod.Mod mod = Global.Instance.modManager.mods[index];
            bool visible = true;
            ModMenuOverride.ModMenuTabs.FilterResult(mod, ref visible);
            if (visible)
            {
                DisplayedMods.Add(mod);
                var row = new UnityEngine.GameObject();
                var references = row.AddComponent<HierarchyReferences>();
                references.References["Title"] = new LocText
                {
                    text = mod.title,
                    fontStyle = TMPro.FontStyles.Bold
                };
                references.References["Description"] = new ToolTip { toolTip = mod.description };
                DisplayedRows.Add(references);
                displayedMods.Add(new DisplayedMod
                {
                    rect_transform = row.transform,
                    mod_index = index
                });
            }
        }
        ModMenuOverride.BuildDisplayPatch.Postfix(this, displayedMods);
    }

    private void UpdateToggleAllButton()
    {
        ToggleAllUpdateCount++;
        AnyDisplayedModDisabled = DisplayedMods.Any(mod => !mod.IsEnabledForActiveDlc());
    }
}

public sealed class MainMenu
{
    public UnityEngine.GameObject gameObject = new();
}

public sealed class App
{
    public static App instance = new();
    internal int RestartCount;

    public void Restart() => RestartCount++;
}

public sealed class Global
{
    public static Global Instance { get; set; }
    public KMod.Manager modManager;
}
