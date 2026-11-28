using System;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class ChangePersonImageDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public ChangePersonImageDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        // Built directly rather than through ActivatorUtilities: the actor's ID is null when the dialog has to look the person up by name, and
        // a null argument leaves ActivatorUtilities unable to match the constructor (Change Image on a cast member then threw and closed the app).
        public ChangePersonImageDialog Create(string id, string? actorsName, string? actorsID, bool isMovieActor)
        {
            return new ChangePersonImageDialog(id, actorsName, actorsID, isMovieActor,
                _serviceProvider.GetRequiredService<ITMDBMetadataService>(),
                _serviceProvider.GetRequiredService<ITVDBMetadataService>(),
                _serviceProvider.GetRequiredService<IDialogService>());
        }
    }
}
