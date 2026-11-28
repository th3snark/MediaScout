using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // A show whose name is only a number ("1923") used to open the "Enter TV Show Name" box empty, because the four-digit filter that
    // strips a year from a longer name removed the whole title.
    public class MetadataSearchNumericTitleTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutNumeric_" + Guid.NewGuid().ToString("N"));

        public MetadataSearchNumericTitleTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Theory]
        [InlineData("1923")]
        [InlineData("1670")]
        public async Task TheSearchBox_StartsWithTheNumberTheShowIsCalled(string name)
        {
            List<string?> offered = [];
            IDialogService dialogs = FakeService.Create<IDialogService>(
                ("ShowSearchTermPrompt", (Func<object?[], object?>)(args =>
                {
                    offered.Add((string?)args[1]);
                    return (DecisionType.Cancel, (string?)null, (string?)null, (string?)null);
                })));
            MetadataSearchService service = new(FakeService.Create<ITMDBMetadataService>(), FakeService.Create<ITVDBMetadataService>(), dialogs, new WeakReferenceMessenger());

            await service.SearchForIdAsync(new TVShow(_dir, name, false), false, name, null, false, true, TestContext.Current.CancellationToken);

            Assert.Equal([name], offered);
        }
    }
}
