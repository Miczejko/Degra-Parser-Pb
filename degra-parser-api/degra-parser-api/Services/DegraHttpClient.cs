using Microsoft.Extensions.Options;

namespace degra_parser_api.Services
{
    public static class DegraHttpClient
    {
        /// <summary>
        /// Registers <see cref="IHttpClientFactory"/> and gives every client it creates the app's User-Agent
        /// (<see cref="ScheduleSyncOptions.UserAgent"/>, NFR-EXT-02). The only HTTP the API does is to degra.
        /// </summary>
        public static IServiceCollection AddDegraHttpClient(this IServiceCollection services)
        {
            services.AddHttpClient();
            services.ConfigureHttpClientDefaults(client => client.ConfigureHttpClient((sp, http) =>
                http.DefaultRequestHeaders.UserAgent.ParseAdd(
                    sp.GetRequiredService<IOptions<ScheduleSyncOptions>>().Value.UserAgent)));
            return services;
        }
    }
}
