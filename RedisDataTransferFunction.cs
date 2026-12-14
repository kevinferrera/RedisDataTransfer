using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace RedisDataTransfer;

public class RedisDataTransferFunction
{
    private readonly RedisConnections _connections;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RedisDataTransferFunction> _logger;

    public RedisDataTransferFunction(RedisConnections connections, IConfiguration configuration, ILogger<RedisDataTransferFunction> logger)
    {
        _connections = connections;
        _configuration = configuration;
        _logger = logger;
    }

    [Function("RedisDataTransfer")]
    public async Task Run([TimerTrigger("%TRANSFER_SCHEDULE%", UseMonitor = true, RunOnStartup = true)] TimerInfo timerInfo, CancellationToken cancellationToken)
    {
        var execute = ReadBool("TRANSFER_EXECUTE", defaultValue: false);
        var replace = ReadBool("TRANSFER_REPLACE_EXISTING", defaultValue: false);
        var match = _configuration["TRANSFER_MATCH"] ?? "*reset*";
        var sourceDatabaseNumber = ReadInt("SOURCE_REDIS_DATABASE", 2);
        var targetDatabaseNumber = ReadInt("TARGET_REDIS_DATABASE", 0);
        var sourceDatabase = _connections.Source.GetDatabase(sourceDatabaseNumber);
        var targetDatabase = _connections.Target.GetDatabase(targetDatabaseNumber);

        _logger.LogInformation(
            "Redis key transfer {Mode} started. Source DB {SourceDatabase}; target DB {TargetDatabase}; match {Match}; replace existing {Replace}.",
            execute ? "WRITE" : "PREVIEW",
            sourceDatabaseNumber,
            targetDatabaseNumber,
            match,
            replace);

        var summary = new TransferSummary();
        foreach (var endpoint in _connections.Source.GetEndPoints())
        {
            var server = _connections.Source.GetServer(endpoint);
            if (!server.IsConnected)
            {
                _logger.LogWarning("Skipping disconnected source endpoint {Endpoint}.", endpoint);
                continue;
            }

            foreach (var key in server.Keys(
                         database: sourceDatabaseNumber,
                         pattern: match,
                         pageSize: 500))
            {
                cancellationToken.ThrowIfCancellationRequested();
                summary.Matched++;

                try
                {
                    if (!replace && await targetDatabase.KeyExistsAsync(key).ConfigureAwait(false))
                    {
                        summary.SkippedExisting++;
                        continue;
                    }

                    var dump = await sourceDatabase.KeyDumpAsync(key).ConfigureAwait(false);
                    var ttl = await sourceDatabase.KeyTimeToLiveAsync(key).ConfigureAwait(false);
                    if (dump is null || (ttl.HasValue && ttl.Value <= TimeSpan.Zero))
                    {
                        summary.SkippedExpired++;
                        continue;
                    }

                    if (!execute)
                    {
                        summary.WouldCopy++;
                        continue;
                    }

                    if (replace)
                    {
                        var ttlMilliseconds = ttl.HasValue
                            ? Math.Max(1L, (long)Math.Ceiling(ttl.Value.TotalMilliseconds))
                            : 0L;

                        await targetDatabase.ExecuteAsync(
                            "RESTORE", key, ttlMilliseconds, dump, "REPLACE");
                    }
                    else
                    {
                        await targetDatabase.KeyRestoreAsync(key, dump, ttl);
                    }
                }
                catch (RedisServerException exception) when (
                    !replace && exception.Message.Contains("BUSYKEY", StringComparison.OrdinalIgnoreCase))
                {
                    summary.SkippedExisting++;
                }
                catch (Exception exception) when (exception is RedisException or IOException)
                {
                    summary.Failed++;
                    _logger.LogError(exception, "Failed to transfer one matching Redis key.");
                }
            }
        }

        _logger.LogInformation(
            "Redis key transfer finished. Matched={Matched}; WouldCopy={WouldCopy}; Copied={Copied}; SkippedExisting={SkippedExisting}; SkippedExpired={SkippedExpired}; Failed={Failed}.",
            summary.Matched,
            summary.WouldCopy,
            summary.Copied,
            summary.SkippedExisting,
            summary.SkippedExpired,
            summary.Failed);

        if (summary.Failed > 0)
        {
            throw new InvalidOperationException(
                $"Redis key transfer completed with {summary.Failed} failed key(s). See function logs.");
        }
    }

    private bool ReadBool(string name, bool defaultValue) =>
        bool.TryParse(_configuration[name], out var value) ? value : defaultValue;

    private int ReadInt(string name, int defaultValue) =>
        int.TryParse(_configuration[name], out var value) ? value : defaultValue;

    private class TransferSummary
    {
        public int Matched { get; set; }
        public int WouldCopy { get; set; }
        public int Copied { get; set; }
        public int SkippedExisting { get; set; }
        public int SkippedExpired { get; set; }
        public int Failed { get; set; }
    }
}