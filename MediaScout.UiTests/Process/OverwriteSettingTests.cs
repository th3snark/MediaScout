using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

// The Overwrite Files and Silent Mode settings. Whatever they say, Process must never destroy a video or stop to ask, so the
// folder-merge cases run once with Overwrite off and once with it on.
[Trait("Area", "Overwrite")]
public class OverwriteSettingTests : TvTestBase
{
    public OverwriteSettingTests(AppFixture app) : base(app)
    {
    }

    private void WithGeneralTab(Action<Window> change) => WithSettingsTab("General", "chkOverwrite", change);

    [UiFact]
    public void SilentMode_TurnsOverwriteOnWithIt_AndBothAreSaved()
    {
        ResetLibrary();
        WithGeneralTab(d =>
        {
            Assert.False(ById(d, "chkOverwrite")!.AsCheckBox().IsChecked);
            Assert.False(ById(d, "chkSilentMode")!.AsCheckBox().IsChecked);
        });
        try
        {
            WithGeneralTab(d =>
            {
                SetChecked(d, "chkSilentMode", true);
                Wait(() => ById(d, "chkOverwrite")!.AsCheckBox().IsChecked == true, "Overwrite to follow Silent Mode");
            });

            Assert.Equal("True", App.SavedSetting("SilentMode"));
            Assert.Equal("True", App.SavedSetting("OverWriteFiles"));
        }
        finally
        {
            WithGeneralTab(d =>
            {
                SetChecked(d, "chkSilentMode", false);
                SetChecked(d, "chkOverwrite", false);
            });
        }

        Assert.Equal("False", App.SavedSetting("SilentMode"));
        Assert.Equal("False", App.SavedSetting("OverWriteFiles"));
    }

    [UiFact]
    public void OverwriteOnItsOwn_IsSaved_AndSilentModeStaysOff()
    {
        ResetLibrary();
        try
        {
            WithGeneralTab(d => SetChecked(d, "chkOverwrite", true));

            Assert.Equal("True", App.SavedSetting("OverWriteFiles"));
            Assert.NotEqual("True", App.SavedSetting("SilentMode"));
        }
        finally
        {
            WithGeneralTab(d => SetChecked(d, "chkOverwrite", false));
        }

        Assert.Equal("False", App.SavedSetting("OverWriteFiles"));
    }

    /// <summary>Process Storyville when a folder of the name it is about to get already holds a same-named episode file.</summary>
    private void MergeIntoAFolderHoldingTheSameFile()
    {
        ScriptShows();
        string existing = Path.Combine(Root, "Storyville (2003)", "Season 01");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "Storyville.S01E01.mkv"), "already there");

        (string log, string? dialog) = RunCommandWatching("Process", TestLibrary.Ignored);

        Assert.Null(dialog); // nothing may stop a batch to ask whether to overwrite
        Assert.Contains(": Done", log);
        string[] contents = [.. Directory.GetFiles(Path.Combine(Root, "Storyville (2003)"), "*.mkv", SearchOption.AllDirectories)
            .Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
        Assert.Equal(["already there", "episode Storyville"], contents); // neither video lost, whatever the setting says
    }

    [UiFact]
    public void MergingFoldersWithTheSameFile_KeepsBothVideos_OverwriteOff()
    {
        ResetLibrary();

        MergeIntoAFolderHoldingTheSameFile();
    }

    [UiFact]
    public void MergingFoldersWithTheSameFile_KeepsBothVideos_OverwriteOn()
    {
        ResetLibrary();
        try
        {
            WithGeneralTab(d => SetChecked(d, "chkOverwrite", true));

            MergeIntoAFolderHoldingTheSameFile();
        }
        finally
        {
            WithGeneralTab(d => SetChecked(d, "chkOverwrite", false));
        }
    }

    // A folder that differs from its new name only by case ("slow horses (2022)" -> "Slow Horses (2022)") used to ask "Do you
    // want to rename folder...", even in a batch and even with Overwrite on.
    [UiFact]
    public void ACaseOnlyFolderRename_HappensWithoutAsking()
    {
        ResetLibrary();
        ScriptShows();
        Directory.Move(ShowFolder(TestLibrary.Plain), ShowFolder("slow horses (2022)"));
        Reload();
        Wait(() => Row("slow horses (2022)") is not null, "the lower-case folder to be listed");

        (string log, string? dialog) = RunCommandWatching("Process", "slow horses (2022)");

        Assert.Null(dialog);
        Assert.Contains(": Done", log);
        Assert.Contains("Slow Horses (2022)", Directory.GetDirectories(Root).Select(Path.GetFileName));
        Assert.Equal(3, VideoCount());
    }
}
