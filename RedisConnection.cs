using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace RedisDataTransfer;

public sealed class RedisConnections : IDisposable
{
    private RedisConnections(ConnectionMultiplexer source, ConnectionMultiplexer target)
    {
        Source = source;
        Target = target;
    }

    public ConnectionMultiplexer Source { get; }
    public ConnectionMultiplexer Target { get; }

    public static RedisConnections Create(IConfiguration configuration)
    {
        var source = Connect(configuration, "SOURCE_REDIS");
        try
        {
            var target = Connect(configuration, "TARGET_REDIS");
            return new RedisConnections(source, target);
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    private static ConnectionMultiplexer Connect(IConfiguration configuration, string prefix)
    {
        var host = Required(configuration, $"{prefix}_HOST");
        var password = Required(configuration, $"{prefix}_PASSWORD");
        var port = int.TryParse(configuration[$"{prefix}_PORT"], out var configuredPort)
            ? configuredPort
            : 6380;

        var options = new ConfigurationOptions
        {
            AbortOnConnectFail = false,
            Ssl = true,
            Password = password,
            ConnectTimeout = 10000,
            SyncTimeout = 30000,
            ConnectRetry = 3
        };

        var username = configuration[$"{prefix}_USERNAME"];
        if (!string.IsNullOrWhiteSpace(username))
        {
            options.User = username;
        }

        options.EndPoints.Add(host, port);
        return ConnectionMultiplexer.Connect(options);
    }

    private static string Required(IConfiguration configuration, string name)
    {
        var value = configuration[name];
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"Required application setting '{name}' is missing.");
    }

    public void Dispose()
    {
        Source.Dispose();
        Target.Dispose();
    }
}