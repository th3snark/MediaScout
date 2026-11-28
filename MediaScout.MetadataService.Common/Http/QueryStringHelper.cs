using System;
using System.Collections.Generic;
using System.Text;

namespace MediaScout.MetadataService.Common.Http
{
    /// <summary>
    /// Builds a URL query string ("?a=b&amp;c=d", or "" when there are no parameters) with each name and
    /// value percent-encoded, so the metadata services don't need an ASP.NET Core package just for this.
    /// </summary>
    public static class QueryStringHelper
    {
        public static string Build(IEnumerable<KeyValuePair<string, string>> parameters)
        {
            StringBuilder builder = new();
            foreach (KeyValuePair<string, string> parameter in parameters)
            {
                builder.Append(builder.Length == 0 ? '?' : '&');
                builder.Append(Uri.EscapeDataString(parameter.Key));
                builder.Append('=');
                builder.Append(Uri.EscapeDataString(parameter.Value));
            }

            return builder.ToString();
        }
    }
}
