using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RedisDataTransfer;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices((context, services) =>
    {
        services.AddSingleton(_ => RedisConnections.Create(context.Configuration));
    })
    .Build();

host.Run();
