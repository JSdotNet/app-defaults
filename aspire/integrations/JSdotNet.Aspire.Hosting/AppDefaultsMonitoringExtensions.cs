using System.Globalization;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Azure.Provisioning.OperationalInsights;

namespace Aspire.Hosting;

/// <summary>
/// Application Insights the way every JSdotNet application sets it up (ADR 0012): a Log Analytics workspace with
/// its retention and daily cap, Application Insights on it with the same daily cap, and the default alert rules. Under <c>aspire run</c>
/// it adds nothing, since the dashboard shows the telemetry, unless
/// <see cref="MonitoringOptions.ProvisionWhenRunning"/> is set.
/// </summary>
public static class AppDefaultsMonitoringExtensions
{
    /// <summary>Adds the monitoring resources named after <paramref name="name"/>, with limits from the options.</summary>
    /// <param name="builder">The AppHost builder.</param>
    /// <param name="name">The Application Insights resource; the workspace is <c>{name}-logs</c>, the alerts <c>{name}-alerts</c>.</param>
    /// <param name="configure">Overrides the options read from configuration.</param>
    /// <returns>What was added, for <see cref="WithMonitoring{T}"/>.</returns>
    public static MonitoringResources AddMonitoring(
        this IDistributedApplicationBuilder builder, string name, Action<AppDefaultsHostingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var options = AppDefaultsHostingOptions.Read(builder, configure).Monitoring;
        if (builder.ExecutionContext.IsRunMode && !options.ProvisionWhenRunning)
        {
            return new(null, null);
        }

        var workspace = builder.AddAzureLogAnalyticsWorkspace($"{name}-logs").ConfigureInfrastructure(infrastructure =>
        {
            var logs = infrastructure.GetProvisionableResources().OfType<OperationalInsightsWorkspace>().Single();
            logs.RetentionInDays = options.RetentionDays;
            logs.WorkspaceCapping = new OperationalInsightsWorkspaceCapping { DailyQuotaInGB = options.DailyCapGb };
        });
        var insights = builder.AddAzureApplicationInsights(name, workspace);

        var alerts = builder.AddAlerts($"{name}-alerts", insights)
            .WithParameter("failedRequestPercent", Text(options.FailedRequestPercent))
            .WithParameter("exceptionCount", Text(options.ExceptionCount))
            .WithParameter("p95LatencyMs", Text(options.P95LatencyMs))
            .WithParameter("dailyCapGb", options.DailyCapGb.ToString(CultureInfo.InvariantCulture));
        if (options.HealthUrls.Count > 0)
        {
            alerts.WithHealthChecks([.. options.HealthUrls]);
        }

        return new(insights, alerts);
    }

    /// <summary>Sends the resource's telemetry to the monitoring, when there is any; a local run leaves it on the dashboard.</summary>
    public static IResourceBuilder<T> WithMonitoring<T>(this IResourceBuilder<T> builder, MonitoringResources monitoring)
        where T : IResourceWithEnvironment
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(monitoring);

        return monitoring.Insights is { } insights ? builder.WithReference(insights) : builder;
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The monitoring <see cref="AppDefaultsMonitoringExtensions.AddMonitoring"/> added; both are null under <c>aspire run</c>.</summary>
/// <param name="Insights">The Application Insights resource.</param>
/// <param name="Alerts">The alert rules, to set a limit from an Aspire parameter with <c>WithAlertLimit</c>.</param>
public sealed record MonitoringResources(
    IResourceBuilder<AzureApplicationInsightsResource>? Insights, IResourceBuilder<AzureBicepResource>? Alerts);
