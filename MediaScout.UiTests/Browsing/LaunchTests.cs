using FlaUI.Core.Definitions;
using Xunit;

namespace MediaScout.UiTests;

[Collection(AppCollection.Name)]
[Trait("Area", "Launch")]
public class LaunchTests : UiTestBase
{
    private readonly AppFixture _app;

    public LaunchTests(AppFixture app) : base(app)
    {
        _app = app;
    }

    [UiFact]
    public void TheAppLaunches_AndListsTheScratchLibrary()
    {
        ResetLibrary(); // other areas may have renamed folders; start from the known library
        Assert.NotNull(_app.MainWindow);
        Assert.False(_app.App!.HasExited);

        // The three shows come from the scratch library only (TVFolders in the scratch user.config).
        string[] names = [.. _app.MainWindow.FindAllDescendants(c => c.ByControlType(ControlType.Text)).Select(t => t.Name)];
        foreach (string show in new[] { TestLibrary.WithOverrides, TestLibrary.Ignored, TestLibrary.Plain })
        {
            Assert.Contains(show, names);
        }

        _app.Screenshot("launch");
    }

    [UiFact]
    public void TheRealDataFolders_AreUntouched()
    {
        Assert.Empty(_app.RealDataChanges());
    }
}
