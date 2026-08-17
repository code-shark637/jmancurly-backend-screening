using GameBackend.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IDailyRewardStateStore, InMemoryDailyRewardStateStore>();
        services.AddSingleton<ICurrencyWallet, InMemoryCurrencyWallet>();
        services.AddSingleton(DailyRewardOptions.FromEnvironment());
        services.AddSingleton<IDailyRewardService, DailyRewardService>();
    })
    .Build();

host.Run();
