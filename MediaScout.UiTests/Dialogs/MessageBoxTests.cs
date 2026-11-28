using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// The app's own message box through the real exe, using the Strip confirmation (Yes/No, no owner passed, no explicit default
// beyond No): keyboard behaviour, the Ctrl+C copy, and where it appears. Button clicks and result mapping are covered in-process
// (DialogAndPanelUiTests.CheckAppMessageBox); this is what only a real window and keyboard can show.
[Trait("Area", "MessageBox")]
public class MessageBoxTests : TvTestBase
{
    public MessageBoxTests(AppFixture app) : base(app)
    {
    }

    private Window OpenStripQuestion()
    {
        ResetLibrary();
        StartCommand("Strip", TestLibrary.Plain);
        return Dialog(MessageCaptions.Strip);
    }

    private void AnswerNo(Window ask)
    {
        Press(ask, "No");
        Wait(() => App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
    }

    [UiFact]
    public void AYesNoBox_CannotBeDismissedWithEscOrTheCloseBox_ButItsDefaultIsNo()
    {
        Window ask = OpenStripQuestion();
        try
        {
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Thread.Sleep(600); // a negative check: the box must still be there after Esc
            Assert.NotNull(App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)));

            ask.Close();
            Thread.Sleep(600);
            Assert.NotNull(App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)));

            // The Strip default is No, so Enter declines and nothing is stripped.
            Keyboard.Type(VirtualKeyShort.ENTER);
            Wait(() => App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)) is null, "Enter to answer the question");
            Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Plain), "tvshow.nfo")), "Enter on the default (No) must strip nothing");
        }
        finally
        {
            CloseIfOpen(ask);
        }
    }

    [UiFact]
    public void CtrlC_CopiesTheWholeBoxAsText()
    {
        _ = OpenStripQuestion();
        try
        {
            Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_C);
            Thread.Sleep(300);
            string clipboard = ReadClipboard();
            Assert.Contains(MessageCaptions.Strip, clipboard);
            Assert.Contains("delete all Metadata and images", clipboard);
        }
        finally
        {
            if (App.FindWindowByTitle(MessageCaptions.Strip, TimeSpan.FromMilliseconds(300)) is { } open)
            {
                AnswerNo(open);
            }
        }
    }

    [UiFact]
    public void TheBox_AppearsCentredOnTheMainWindow_WithoutBeingGivenAnOwner()
    {
        Window ask = OpenStripQuestion();
        try
        {
            System.Drawing.Rectangle box = ask.BoundingRectangle;
            System.Drawing.Rectangle main = Main.BoundingRectangle;
            Assert.InRange(Math.Abs((box.Left + (box.Width / 2)) - (main.Left + (main.Width / 2))), 0, 40);
            Assert.InRange(Math.Abs((box.Top + (box.Height / 2)) - (main.Top + (main.Height / 2))), 0, 80);
        }
        finally
        {
            AnswerNo(ask);
        }
    }

    private static string ReadClipboard()
    {
        using Process p = Process.Start(new ProcessStartInfo("powershell", "-NoProfile -Command Get-Clipboard -Raw") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
        string text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return text;
    }
}
