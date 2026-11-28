using System;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.Factories
{
    public class MetadataServicesDialogFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public MetadataServicesDialogFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public MetadataServicesDialog Create()
        {
            return ActivatorUtilities.CreateInstance<MetadataServicesDialog>(_serviceProvider);
        }
    }
}
