using System;

namespace MediaScout.MetadataService.Common
{
    /// <summary>
    /// A metadata service (TMDB/TVDB) returned a response that could not be used - e.g. a 2xx
    /// response whose envelope reports failure, or whose expected data payload was missing/null.
    /// Thrown instead of letting the null/failure propagate silently into a bare NullReferenceException
    /// further downstream, so the failure is diagnosable at its actual source.
    /// </summary>
    public sealed class MetadataServiceResponseException : Exception
    {
        public MetadataServiceResponseException(string message) : base(message) { }

        public MetadataServiceResponseException(string message, Exception inner) : base(message, inner) { }
    }
}
