using System;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class ChangeImageDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public ChangeImageDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public ChangeImageDialog Create(string directory, string id, bool isMovie, int seasonNumber, bool isPosterDialog)
        {
            return ActivatorUtilities.CreateInstance<ChangeImageDialog>(_serviceProvider, directory, id, isMovie, seasonNumber, isPosterDialog);
        }
    }
}
