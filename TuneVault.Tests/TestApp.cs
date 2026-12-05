using Avalonia.Headless;
using TuneVault;

[assembly: AvaloniaTestApplication(typeof(TuneVault.Tests.TestApp))]

namespace TuneVault.Tests;

/// <summary>Real app styles/resources for UI tests, without the desktop composition root.</summary>
public sealed class TestApp : App
{
    public override void OnFrameworkInitializationCompleted()
    {
        // Headless tests create their own windows.
    }
}
