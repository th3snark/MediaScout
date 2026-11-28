using System;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class MainWindowFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public MainWindowFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public MainWindow Create(int selectedTabIndex)
        {
            return ActivatorUtilities.CreateInstance<MainWindow>(_serviceProvider, selectedTabIndex);
        }
    }
}
