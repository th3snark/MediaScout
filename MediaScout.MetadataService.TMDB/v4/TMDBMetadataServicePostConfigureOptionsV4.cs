using Microsoft.Extensions.Options;
using System;

namespace MediaScout.MetadataService.TMDB.v4
{
    internal class TMDBMetadataServicePostConfigureOptionsV4 : IPostConfigureOptions<TMDBMetadataServiceV4Options>
    {
        public void PostConfigure(string? name, TMDBMetadataServiceV4Options options)
        {
            if (!Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var _))
            {
                options.BaseAddress = "https://api.themoviedb.org/";
            }
        }
    }
}
