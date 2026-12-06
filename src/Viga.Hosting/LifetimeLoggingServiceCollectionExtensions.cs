using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Viga.Hosting;

/// <summary>
///     Logs the application, its version and the runtime when the host starts and stops.
/// </summary>
/// <remarks>
///     The host already logs that the application started; these entries add what is needed to read logs from several
///     versions: product name, version, .NET version and operating system, as structured properties
///     (<c>ProductName</c>, <c>Version</c>, <c>DotNetVersion</c>, <c>OperatingSystem</c>).
/// </remarks>
/// <example>
///     <code>
///     builder.Services.AddLifetimeLogging();
///     // Billing 2.3.1 starting on .NET 10.0.1, Ubuntu 24.04.1 LTS
///     </code>
/// </example>
public static class LifetimeLoggingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Logs the application and runtime when the host starts and stops.
        /// </summary>
        /// <returns>The service collection, for chaining.</returns>
        /// <remarks>
        ///     The application is described by the <see cref="AppInfo" /> registered in the services, or else by
        ///     <see cref="AppInfo.FromEntryAssembly" />, which is then registered. Calling it twice logs once.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The service collection is null.</exception>
        public IServiceCollection AddLifetimeLogging()
        {
            ArgumentNullException.ThrowIfNull(services);
            services.TryAddSingleton(_ => AppInfo.FromEntryAssembly());
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, LifetimeLoggingService>());
            return services;
        }
    }
}

internal sealed partial class LifetimeLoggingService(AppInfo appInfo, ILogger<LifetimeLoggingService> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogStarting(logger, appInfo.ProductName, appInfo.SemanticVersion, appInfo.DotNetVersion,
            RuntimeInformation.OSDescription);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopping(logger, appInfo.ProductName, appInfo.SemanticVersion);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "{ProductName} {Version} starting on .NET {DotNetVersion}, {OperatingSystem}")]
    private static partial void LogStarting(ILogger logger, string productName, string version, string dotNetVersion,
        string operatingSystem);

    [LoggerMessage(Level = LogLevel.Information, Message = "{ProductName} {Version} stopping")]
    private static partial void LogStopping(ILogger logger, string productName, string version);
}
