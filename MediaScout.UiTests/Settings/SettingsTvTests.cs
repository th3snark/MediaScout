using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

// The TV Shows tab: formats, their live preview, saving, and that the next Process uses them.
[Trait("Area", "Settings")]
public class SettingsTvTests : TvTestBase
{
    private const string SeasonFormat = "{0} - Season {1}"; // what the scratch user.config starts with

    public SettingsTvTests(AppFixture app) : base(app)
    {
    }

    private void WithTvTab(Action<Window> change) => WithSettingsTab("TV Shows", "txtSeasonNameFormat", change);

    [UiFact]
    public void SeasonNameFormat_PreviewFollowsTyping_IsSaved_AndUsedByTheNextProcess()
    {
        ResetLibrary();
        ScriptShows();
        try
        {
            WithTvTab(dialog =>
            {
                Assert.Equal(SeasonFormat, ValueOf(dialog, "txtSeasonNameFormat"));
                string before = TextOf(ById(dialog, "lblSeasonNameFormatExample"));

                EnterText(dialog, "txtSeasonNameFormat", "S{1}");
                Wait(() => TextOf(ById(dialog, "lblSeasonNameFormatExample")) != before, "the example to change");
                App.Screenshot("settings-tv");
            });

            Assert.Equal("S{1}", App.SavedSetting("SeasonNameFormat"));

            string log = ProcessShows(TestLibrary.Plain);

            Assert.True(File.Exists(Path.Combine(Root, "Slow Horses (2022)", "S1", "Slow Horses - 1x01 - Failure's Contagious.mkv")), "the new season format must apply without a restart");
            Assert.DoesNotContain("[ERR]", log);
        }
        finally
        {
            WithTvTab(dialog => EnterText(dialog, "txtSeasonNameFormat", SeasonFormat));
        }

        Assert.Equal(SeasonFormat, App.SavedSetting("SeasonNameFormat"));
    }
}
