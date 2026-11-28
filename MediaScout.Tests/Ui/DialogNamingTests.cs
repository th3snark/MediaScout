using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // Every window has a unique hidden id and a "MediaScout - <function>" title, and every message box a "MediaScout - <function>"
    // caption, all from DialogNames / MessageCaptions. The UI tests find dialogs by these, so a new window or box that skips
    // them would be invisible to the suite - these tests stop that happening unnoticed.
    public class DialogNamingTests
    {
        private static IEnumerable<(string Name, string Value)> Constants(Type type) =>
            type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (f.Name, (string)f.GetRawConstantValue()!));

        [Fact]
        public void WindowTitlesAndIds_FollowTheConventionAndAreUnique()
        {
            List<(string Name, string Value)> all = [.. Constants(typeof(DialogNames))];
            List<(string Name, string Value)> titles = [.. all.Where(c => c.Name.EndsWith("Title", StringComparison.Ordinal))];
            List<(string Name, string Value)> ids = [.. all.Where(c => c.Name.EndsWith("Id", StringComparison.Ordinal))];

            Assert.NotEmpty(titles);
            Assert.Equal(titles.Count, ids.Count);
            Assert.All(titles, t => Assert.True(t.Name == nameof(DialogNames.MainTitle) ? t.Value == "MediaScout" : t.Value.StartsWith(DialogNames.TitlePrefix, StringComparison.Ordinal), t.Name));
            Assert.All(ids, i => Assert.StartsWith(DialogNames.IdPrefix, i.Value));
            Assert.Equal(titles.Count, titles.Select(t => t.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(ids.Count, ids.Select(i => i.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void MessageCaptions_FollowTheConventionAndAreUnique()
        {
            List<(string Name, string Value)> captions = [.. Constants(typeof(MessageCaptions))];

            Assert.NotEmpty(captions);
            Assert.All(captions, c => Assert.StartsWith(DialogNames.TitlePrefix, c.Value));
            Assert.Equal(captions.Count, captions.Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.DoesNotContain(captions, c => DialogNamesTitles().Contains(c.Value)); // a box must never be mistaken for a window
        }

        private static HashSet<string> DialogNamesTitles() =>
            [.. Constants(typeof(DialogNames)).Where(c => c.Name.EndsWith("Title", StringComparison.Ordinal)).Select(c => c.Value)];

        [Fact]
        public void EveryWindowXaml_UsesDialogNamesForItsTitleAndId()
        {
            string project = Path.Combine(RepoRoot(), "MediaScout");
            List<string> problems = [];
            foreach (string xaml in Directory.EnumerateFiles(project, "*.xaml", SearchOption.AllDirectories).Where(p => !IsBuildOutput(p)))
            {
                string text = File.ReadAllText(xaml);
                Match root = Regex.Match(text, @"<(?!\?|!--)(?<tag>[\w:.]+)");
                if (!root.Success || (root.Groups["tag"].Value != "Window" && root.Groups["tag"].Value != "NavigationWindow"))
                {
                    continue;
                }

                string code = File.Exists(xaml + ".cs") ? File.ReadAllText(xaml + ".cs") : string.Empty;
                bool title = text.Contains("DialogNames.") || code.Contains("DialogNames.");
                bool id = Regex.IsMatch(text, @"AutomationProperties\.AutomationId=""\{x:Static [\w:]+DialogNames\.") || code.Contains("SetAutomationId");
                if (!title || !id)
                {
                    problems.Add($"{Path.GetFileName(xaml)}: title from DialogNames={title}, automation id from DialogNames={id}");
                }
            }

            Assert.Empty(problems);
        }

        [Fact]
        public void NoWindowCode_SetsItsTitleToALiteral()
        {
            string project = Path.Combine(RepoRoot(), "MediaScout");
            List<string> problems = [];
            foreach (string xaml in Directory.EnumerateFiles(project, "*.xaml", SearchOption.AllDirectories).Where(p => !IsBuildOutput(p) && File.Exists(p + ".cs")))
            {
                string code = File.ReadAllText(xaml + ".cs");
                foreach (Match literal in Regex.Matches(code, @"(?<![\w.])Title\s*=\s*(\$?""|string\.Format|String\.Format)"))
                {
                    problems.Add($"{Path.GetFileName(xaml)}.cs: {code.Substring(literal.Index, Math.Min(60, code.Length - literal.Index)).Split('\n')[0].Trim()}");
                }
            }

            Assert.Empty(problems);
        }

        [Fact]
        public void EveryMessageBox_UsesAMessageCaption()
        {
            string project = Path.Combine(RepoRoot(), "MediaScout");
            List<string> problems = [];
            // SettingsInteraction.Confirm is a pass-through: the Settings view models hand it a MessageCaptions constant.
            string[] passThroughs = ["AppMessageBox.cs", "SettingsInteraction.cs"];
            foreach (string cs in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories).Where(p => !IsBuildOutput(p) && !passThroughs.Contains(Path.GetFileName(p))))
            {
                string text = File.ReadAllText(cs);
                foreach (Match call in Regex.Matches(text, @"MessageBox\.Show\("))
                {
                    int end = text.IndexOf(';', call.Index);
                    string statement = text.Substring(call.Index, (end < 0 ? text.Length : end) - call.Index);
                    if (!statement.Contains("MessageCaptions."))
                    {
                        problems.Add($"{Path.GetFileName(cs)}: {statement.Split('\n')[0].Trim()}");
                    }
                }
            }

            Assert.Empty(problems);
        }

        // Every message box is the app's own (AppMessageBox), so it is themed and a UI test can find its buttons by automation id.
        // AppMessageBox.cs itself keeps one native call, the fallback for before the Application exists.
        [Fact]
        public void NoCode_CallsTheSystemMessageBox()
        {
            string project = Path.Combine(RepoRoot(), "MediaScout");
            List<string> problems = [];
            foreach (string cs in Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories).Where(p => !IsBuildOutput(p) && Path.GetFileName(p) != "AppMessageBox.cs"))
            {
                foreach (string line in File.ReadLines(cs).Where(l => Regex.IsMatch(l, @"(?<!App)MessageBox\.Show\(") && !l.TrimStart().StartsWith("//", StringComparison.Ordinal)))
                {
                    problems.Add($"{Path.GetFileName(cs)}: {line.Trim()}");
                }
            }

            Assert.Empty(problems);
        }

        private static bool IsBuildOutput(string path) => path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}");

        private static string RepoRoot()
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MediaScout.slnx")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new InvalidOperationException("MediaScout.slnx not found above " + AppContext.BaseDirectory);
        }
    }
}
