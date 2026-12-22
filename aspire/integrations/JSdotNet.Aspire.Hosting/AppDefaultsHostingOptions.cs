using Microsoft.Extensions.Configuration;

namespace Aspire.Hosting;

/// <summary>
/// The choices an AppHost may make per machine or environment, read from the <c>AppDefaults</c> section of its
/// configuration (appsettings, user secrets, environment variables). Every choice has the team's default, so an
/// AppHost that sets nothing gets the same resources as every other app.
/// </summary>
public sealed class AppDefaultsHostingOptions
{
    /// <summary>The configuration section the options are read from.</summary>
    public const string SectionName = "AppDefaults";

    /// <summary>Where a database runs under <c>aspire run</c>. Deployed, it is always the Azure service.</summary>
    public LocalDatabase LocalDatabase { get; set; } = LocalDatabase.Container;

    /// <summary>The Application Insights choices.</summary>
    public MonitoringOptions Monitoring { get; set; } = new();

    internal static AppDefaultsHostingOptions Read(IDistributedApplicationBuilder builder, Action<AppDefaultsHostingOptions>? configure)
    {
        var options = builder.Configuration.GetSection(SectionName).Get<AppDefaultsHostingOptions>() ?? new();
        configure?.Invoke(options);
        return options;
    }
}

/// <summary>Where a database runs under <c>aspire run</c>.</summary>
public enum LocalDatabase
{
    /// <summary>A container with a data volume that outlives one <c>aspire run</c>. Needs Docker or Podman.</summary>
    Container,

    /// <summary>
    /// A server already on the machine, such as SQL Server Developer Edition: the AppHost reads
    /// <c>ConnectionStrings:{database}</c> from its configuration, best kept in user secrets.
    /// </summary>
    Instance,
}

/// <summary>The Application Insights choices (ADR 0012); the limits are per environment.</summary>
public sealed class MonitoringOptions
{
    /// <summary>Also provisions Application Insights under <c>aspire run</c>; off, a local run uses the dashboard only.</summary>
    public bool ProvisionWhenRunning { get; set; }

    /// <summary>The days the Log Analytics workspace keeps telemetry.</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>
    /// The GB a day Application Insights and its workspace each ingest before they stop, so telemetry cannot run up
    /// the bill; the Telemetry rule reports a cap reached.
    /// </summary>
    public double DailyCapGb { get; set; } = 1;

    /// <summary>The share of 5xx responses, in percent, above which Failed requests fires.</summary>
    public int FailedRequestPercent { get; set; } = 5;

    /// <summary>The exceptions in five minutes above which Exceptions fires.</summary>
    public int ExceptionCount { get; set; } = 10;

    /// <summary>The 95th percentile of request time, in milliseconds, above which Latency fires.</summary>
    public int P95LatencyMs { get; set; } = 1000;

    /// <summary>The public <c>/health</c> URLs Availability checks, one per deployed service.</summary>
    public IList<string> HealthUrls { get; } = [];
}
