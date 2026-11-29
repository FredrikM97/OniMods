global using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string methodName) { }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HarmonyPrefix : Attribute { }
}

public sealed class Uprootable
{
    public int Cell;

    public void MarkForDig(bool instantOnDebug = true) { }
    public void Dig() { }
}

public static class Grid
{
    public static readonly bool[] Solid = new bool[100];

    public static int PosToCell(Uprootable plant) => plant.Cell;
    public static bool IsValidCell(int cell) => cell >= 0 && cell < Solid.Length;
}
