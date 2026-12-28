namespace IacAgent.Host.Tests;

/// <summary>Skips the test on Windows, which has no execute bit.</summary>
public sealed class UnixFactAttribute : FactAttribute
{
    public UnixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "Needs Unix file modes.";
        }
    }
}
