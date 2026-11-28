using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class UserDataLocationsTests
    {
        private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout");

        [Theory]
        [InlineData("Settings")]
        [InlineData("Logs")]
        [InlineData("Presets")]
        public void Resolve_InstalledBuild_UsesTheOriginalFolder(string folder)
        {
            Assert.Equal(Path.Combine(Root, folder), UserDataLocations.Resolve(folder, isDevelopmentBuild: false));
        }

        [Theory]
        [InlineData("Settings")]
        [InlineData("Logs")]
        [InlineData("Presets")]
        public void Resolve_DevelopmentBuild_UsesASeparateDevFolder(string folder)
        {
            Assert.Equal(Path.Combine(Root, folder + "-Dev"), UserDataLocations.Resolve(folder, isDevelopmentBuild: true));
        }
    }
}
