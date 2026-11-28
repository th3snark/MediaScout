using System;

namespace MediaScout.MetadataService.Common
{
    // Result of a best-effort, live check of a metadata provider's published API spec version.
    public sealed class ApiSpecVersionInfo
    {
        public string? Version { get; init; }
        public DateTimeOffset CheckedAtUtc { get; init; }
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }

        public static ApiSpecVersionInfo Succeeded(string version, DateTimeOffset checkedAtUtc) =>
            new()
            { Version = version, CheckedAtUtc = checkedAtUtc, Success = true };

        public static ApiSpecVersionInfo Failed(string errorMessage, DateTimeOffset checkedAtUtc) =>
            new()
            { Success = false, ErrorMessage = errorMessage, CheckedAtUtc = checkedAtUtc };
    }
}
