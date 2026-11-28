using System;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class ChangeTVBannerDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public ChangeTVBannerDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public ChangeTVBannerDialog Create(string tvShowID, int seasonNumber = -1)
        {
            return ActivatorUtilities.CreateInstance<ChangeTVBannerDialog>(_serviceProvider, tvShowID, seasonNumber);
        }
    }
}
