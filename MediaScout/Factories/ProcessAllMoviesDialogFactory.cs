using System;
using System.Collections.ObjectModel;
using MediaScout.GUITypes;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class ProcessAllMoviesDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public ProcessAllMoviesDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public ProcessAllMoviesDialog Create(ObservableCollection<Movie> movies, string language)
        {
            return ActivatorUtilities.CreateInstance<ProcessAllMoviesDialog>(_serviceProvider, movies, language);
        }
    }
}
