namespace ChatMixr.Mixing.Tests;

/// <summary>The harness's one assertion, for scenario files outside Program.cs.</summary>
internal static class Checks
{
    /// <summary>Fail the scenario with <paramref name="what"/> when <paramref name="condition"/> is false.</summary>
    public static void Check(bool condition, string what)
    {
        if (!condition)
        {
            throw new Exception(what);
        }
    }

    /// <summary>True when a level is within a thousandth of <paramref name="expected"/>.</summary>
    public static bool Near(float? value, float expected) => value is float v && Math.Abs(v - expected) < 0.001f;
}
