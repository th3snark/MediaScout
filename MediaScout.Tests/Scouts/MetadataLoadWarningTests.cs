using System;
using System.Collections.Generic;
using System.IO;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.Messages;
using Xunit;

namespace MediaScout.Tests
{
    // A metadata file that cannot be parsed is a transcript warning, never a modal box (these loads run inside batch operations).
    public class MetadataLoadWarningTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutLoadWarning_" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _warnings = [];

        public MetadataLoadWarningTests()
        {
            Directory.CreateDirectory(_dir);
            WeakReferenceMessenger.Default.Register<MetadataLoadWarningTests, TranscriptLineMessage>(this, (r, m) => r._warnings.Add(m.Text));
        }

        public void Dispose()
        {
            WeakReferenceMessenger.Default.UnregisterAll(this);
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Fact]
        public void TVShow_WithACorruptNfo_LoadsNothing_AndWarnsInTheTranscript()
        {
            File.WriteAllText(Path.Combine(_dir, "tvshow.nfo"), "<tvshow><broken");

            TVShow show = new(_dir, "The Bridge", false);
            bool loaded = show.LoadFromNFO();

            Assert.False(loaded);
            Assert.Contains(_warnings, w => w.Contains("Failed to load metadata") && w.Contains("tvshow.nfo"));
            Assert.Equal("<tvshow><broken", File.ReadAllText(Path.Combine(_dir, "tvshow.nfo"))); // left untouched
        }

        [Fact]
        public void Movie_WithACorruptNfo_LoadsNothing_AndWarnsInTheTranscript()
        {
            File.WriteAllText(Path.Combine(_dir, "movie.nfo"), "<movie><broken");

            Movie movie = new(_dir, "Heat", false);
            bool loaded = movie.LoadFromNFO();

            Assert.False(loaded);
            Assert.Contains(_warnings, w => w.Contains("Failed to load metadata") && w.Contains("movie.nfo"));
        }
    }
}
