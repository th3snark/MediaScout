using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SeasonFolderPaddingMigrationTests
    {
        private const string Header = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<configuration>\n  <userSettings>\n    <MediaScout.Properties.Settings>\n";
        private const string Footer = "    </MediaScout.Properties.Settings>\n  </userSettings>\n</configuration>\n";

        private static string Write(string settings)
        {
            string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".config");
            File.WriteAllText(path, Header + settings + Footer);
            return path;
        }

        [Fact]
        public void CopiesTheOldFilePaddingIntoTheNewFolderSetting()
        {
            string path = Write("      <setting name=\"SeasonNumZeroPadding\" serializeAs=\"String\">\n        <value>2</value>\n      </setting>\n");
            try
            {
                Assert.True(SettingsBackupHelper.SeedSettingFromOther(path, "SeasonFolderNumZeroPadding", "SeasonNumZeroPadding"));
                string text = File.ReadAllText(path);
                Assert.Contains("name=\"SeasonFolderNumZeroPadding\"", text);
                Assert.Matches("SeasonFolderNumZeroPadding[^>]*>\\s*<value>2</value>", text);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void LeavesAnExistingFolderSettingAlone_AndIsRepeatSafe()
        {
            string path = Write(
                "      <setting name=\"SeasonNumZeroPadding\" serializeAs=\"String\">\n        <value>2</value>\n      </setting>\n" +
                "      <setting name=\"SeasonFolderNumZeroPadding\" serializeAs=\"String\">\n        <value>0</value>\n      </setting>\n");
            try
            {
                Assert.False(SettingsBackupHelper.SeedSettingFromOther(path, "SeasonFolderNumZeroPadding", "SeasonNumZeroPadding"));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void DoesNothingWhenThereIsNoOldValue()
        {
            string path = Write("      <setting name=\"SilentMode\" serializeAs=\"String\">\n        <value>False</value>\n      </setting>\n");
            try
            {
                Assert.False(SettingsBackupHelper.SeedSettingFromOther(path, "SeasonFolderNumZeroPadding", "SeasonNumZeroPadding"));
            }
            finally { File.Delete(path); }
        }
    }
}
