using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // A video moved into a folder must never replace a different file already there: it takes the next free "#n" name.
    public class FreeNumberedPathTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutFreePath_" + Guid.NewGuid().ToString("N"));

        public FreeNumberedPathTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Fact]
        public void AFreePath_IsReturnedAsIs()
        {
            string path = Path.Combine(_dir, "Film.mkv");

            Assert.Equal(path, FileSystemHelper.GetFreeNumberedPath(path));
        }

        [Fact]
        public void ATakenPath_GetsTheFirstFreeNumber()
        {
            string path = Path.Combine(_dir, "Film.mkv");
            File.WriteAllText(path, "a");

            Assert.Equal(Path.Combine(_dir, "Film #2.mkv"), FileSystemHelper.GetFreeNumberedPath(path));

            File.WriteAllText(Path.Combine(_dir, "Film #2.mkv"), "b");
            File.WriteAllText(Path.Combine(_dir, "Film #3.mkv"), "c");

            Assert.Equal(Path.Combine(_dir, "Film #4.mkv"), FileSystemHelper.GetFreeNumberedPath(path));
        }
    }
}
