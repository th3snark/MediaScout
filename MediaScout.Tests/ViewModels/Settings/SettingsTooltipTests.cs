using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MediaScout.Tests
{
    // Every control on a Settings tab explains itself in a tooltip, and a long tooltip is broken into short lines rather than left as
    // one run-on string. The XAML is read as text, so this needs no window (and no second [WpfFact]).
    public class SettingsTooltipTests
    {
        private static readonly string[] InteractiveControls = ["CheckBox", "ComboBox", "Button", "TextBox", "RevealableSecretUserControl"];

        // Controls whose tooltip is assigned in code behind (SettingsSubtitlesPanel builds a formatted one) rather than in XAML.
        private static readonly string[] TooltipSetInCode = ["txtSubtitleLanguages"];

        private const int LongTooltip = 80;
        private const int LongestLine = 70;

        private static string PanelsFolder()
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "MediaScout.slnx")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            Assert.NotNull(dir);
            return Path.Combine(dir!, "MediaScout", "SettingsPanels");
        }

        private static IEnumerable<(string File, string Name, string? Tip)> Controls()
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            foreach (string file in Directory.GetFiles(PanelsFolder(), "Settings*Panel.xaml"))
            {
                foreach (XElement e in XDocument.Load(file).Descendants().Where(e => InteractiveControls.Contains(e.Name.LocalName)))
                {
                    yield return (Path.GetFileName(file), (string?)e.Attribute(x + "Name") ?? e.Name.LocalName, (string?)e.Attribute("ToolTip"));
                }
            }
        }

        // A secret box that is not bound shows nothing and ignores what is typed, while the Test button still reads the saved value
        // (the TVDB boxes were like that). Each one must bind its value and the Show Keys switch.
        [Fact]
        public void EverySecretBox_IsBoundToItsSettingAndToShowKeys()
        {
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            List<string> unbound = [];
            foreach (string file in Directory.GetFiles(PanelsFolder(), "Settings*Panel.xaml"))
            {
                foreach (XElement e in XDocument.Load(file).Descendants().Where(e => e.Name.LocalName == "RevealableSecretUserControl"))
                {
                    string value = (string?)e.Attribute("Value") ?? string.Empty;
                    string revealed = (string?)e.Attribute("IsRevealed") ?? string.Empty;
                    if (!value.StartsWith("{Binding ", StringComparison.Ordinal) || !revealed.Contains("ShowAllKeys", StringComparison.Ordinal))
                    {
                        unbound.Add($"{Path.GetFileName(file)}: {(string?)e.Attribute(x + "Name")}");
                    }
                }
            }

            Assert.True(unbound.Count == 0, "Secret boxes not bound to a setting and to ShowAllKeys:" + Environment.NewLine + string.Join(Environment.NewLine, unbound));
        }

        [Fact]
        public void EverySettingsControl_HasATooltip()
        {
            List<string> missing = [.. Controls()
                .Where(c => string.IsNullOrWhiteSpace(c.Tip) && !TooltipSetInCode.Contains(c.Name))
                .Select(c => $"{c.File}: {c.Name}")];

            Assert.True(missing.Count == 0, "Settings controls without a ToolTip:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
        }

        [Fact]
        public void LongTooltips_AreBrokenIntoShortLines()
        {
            List<string> bad = [.. Controls()
                .Where(c => c.Tip is { Length: > LongTooltip } tip && (!tip.Contains('\n') || tip.Split('\n').Any(l => l.Length > LongestLine)))
                .Select(c => $"{c.File}: {c.Name}")];

            Assert.True(bad.Count == 0, $"Tooltips over {LongTooltip} characters need line breaks (&#10;), with no line over {LongestLine}:" + Environment.NewLine + string.Join(Environment.NewLine, bad));
        }
    }
}
