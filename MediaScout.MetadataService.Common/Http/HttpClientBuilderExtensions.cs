using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace MediaScout.MetadataService.Common.Http
{
    public static class HttpClientBuilderExtensions
    {
        private const int MaxTransientRetries = 5;

        /// <summary>
        /// Retries transient failures (5xx, 408, 429, network errors) up to five times with jittered exponential
        /// backoff starting around one second, logging each retry against <typeparamref name="TCategory"/>.
        /// </summary>
        public static IHttpClientBuilder AddTransientRetry<TCategory>(this IHttpClientBuilder builder, string serviceName)
        {
            builder.AddResilienceHandler($"{serviceName}-transient-retry", (pipeline, context) =>
            {
                ILogger logger = context.ServiceProvider.GetRequiredService<ILogger<TCategory>>();

                pipeline.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
                {
                    ShouldHandle = args => ValueTask.FromResult(HttpClientResiliencePredicates.IsTransient(args.Outcome)),
                    MaxRetryAttempts = MaxTransientRetries,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = TimeSpan.FromSeconds(1),
                    OnRetry = args =>
                    {
                        logger.LogWarning(args.Outcome.Exception, "{Service} request failed transiently (attempt {Attempt}, status {Status}); retrying after {Delay}.",
                            serviceName, args.AttemptNumber + 1, args.Outcome.Result?.StatusCode, args.RetryDelay);
                        return default;
                    },
                });
            });

            return builder;
        }

        /// <summary>
        /// Adds an outermost handler that, on a 401, calls <paramref name="refreshCredentials"/> and resends the
        /// request once; see <see cref="UnauthorizedRetryHandler"/>.
        /// </summary>
        public static IHttpClientBuilder AddUnauthorizedRetry(this IHttpClientBuilder builder,
            Func<IServiceProvider, HttpRequestMessage, CancellationToken, Task<bool>> refreshCredentials)
        {
            return builder.AddHttpMessageHandler(serviceProvider =>
                new UnauthorizedRetryHandler((request, cancellationToken) => refreshCredentials(serviceProvider, request, cancellationToken)));
        }
    }
}
