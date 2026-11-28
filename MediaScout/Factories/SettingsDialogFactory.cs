using System;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class SettingsDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public SettingsDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public SettingsDialog Create(MainWindow owner)
        {
            return ActivatorUtilities.CreateInstance<SettingsDialog>(_serviceProvider, owner);
        }
    }
}
