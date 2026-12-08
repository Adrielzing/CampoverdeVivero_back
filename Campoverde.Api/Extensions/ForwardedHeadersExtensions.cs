using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Campoverde.Api.Extensions;

public static class ForwardedHeadersExtensions
{
    /// <summary>
    /// X-Forwarded-For solo se acepta de los proxies listados (además del local): si no, cualquiera
    /// podría inventarse una IP y saltarse el límite de intentos.
    /// </summary>
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var proxy in Values(configuration, "ForwardedHeaders:KnownProxies"))
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in Values(configuration, "ForwardedHeaders:KnownNetworks"))
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });

    private static IEnumerable<string> Values(IConfiguration configuration, string section) =>
        (configuration.GetSection(section).Get<string[]>() ?? []).Where(v => !string.IsNullOrWhiteSpace(v));
}
