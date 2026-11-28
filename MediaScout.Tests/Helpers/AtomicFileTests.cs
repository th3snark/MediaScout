using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class AtomicFileTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("atomicfile").FullName;

        public void Dispose() => Directory.Delete(_folder, recursive: true);

        [Fact]
        public void WriteAllText_CreatesAndOverwrites_LeavingNoTempFile()
        {
            string path = Path.Combine(_folder, "movie.nfo");

            AtomicFile.WriteAllText(path, "first");
            AtomicFile.WriteAllText(path, "second");

            Assert.Equal("second", File.ReadAllText(path));
            Assert.Equal([path], Directory.GetFileSystemEntries(_folder));
        }

        [Fact]
        public void Write_WhenWriterThrows_KeepsPreviousContentAndRemovesTempFile()
        {
            string path = Path.Combine(_folder, "movie.nfo");
            File.WriteAllText(path, "original");

            Assert.Throws<InvalidOperationException>(() => AtomicFile.Write(path, writer =>
            {
                writer.Write("partial");
                throw new InvalidOperationException();
            }));

            Assert.Equal("original", File.ReadAllText(path));
            Assert.Single(Directory.GetFileSystemEntries(_folder));
        }
    }
}
