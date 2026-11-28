using Xunit;

namespace MediaScout.UiTests;

/// <summary>One app instance shared by every UI test class (they cannot run in parallel: one single-instance mutex, one desktop).</summary>
[CollectionDefinition(Name)]
public sealed class AppCollection : ICollectionFixture<AppFixture>
{
    public const string Name = "MediaScout app";
}
