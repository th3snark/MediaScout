using System.Runtime.CompilerServices;
using Xunit;

namespace MediaScout.UiTests;

/// <summary>Skipped (not failed) unless the UI tests are enabled and no real MediaScout is running.</summary>
public sealed class UiFactAttribute : FactAttribute
{
    public UiFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        Skip = AppFixture.SkipReason();
    }
}
