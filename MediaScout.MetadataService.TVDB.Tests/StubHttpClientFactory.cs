using System;
using System.Net.Http;

namespace MediaScout.MetadataService.TVDB.Tests
{
    internal sealed class StubHttpClientFactory : IHttpClientFactory
    {
        private readonly Func<string, HttpClient> _clientProvider;

        public StubHttpClientFactory(Func<string, HttpClient> clientProvider)
        {
            _clientProvider = clientProvider;
        }

        public HttpClient CreateClient(string name) => _clientProvider(name);
    }
}
