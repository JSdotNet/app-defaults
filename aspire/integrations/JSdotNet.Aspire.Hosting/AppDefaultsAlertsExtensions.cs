using System.Text.Json.Nodes;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;

namespace Aspire.Hosting;

/// <summary>
/// The default Azure Monitor alert rules of a deployed app (ADR 0012): failed requests, exceptions,
/// latency, background work, telemetry and availability, one action group, and a Logic App that relays an
/// alert to GitHub as a <c>repository_dispatch</c>. Shipped as Bicep inside this package, so an app writes
/// none.
/// </summary>
public static class AppDefaultsAlertsExtensions
{
    /// <summary>The <c>event_type</c> of the <c>repository_dispatch</c> the relay sends.</summary>
    public const string DispatchEvent = "azure-alert";

    private const string TemplateResource = "JSdotNet.Aspire.Hosting.alerts.bicep";

    /// <summary>
    /// Adds the alert rules over <paramref name="insights"/>, with two Aspire parameters each environment
    /// sets: <c>{name}-github-repository</c> (owner/name) and the secret <c>{name}-github-token</c>.
    /// </summary>
    /// <param name="builder">The AppHost builder.</param>
    /// <param name="name">The resource name, which also prefixes its parameters.</param>
    /// <param name="insights">The Application Insights resource the rules watch.</param>
    /// <returns>The alerts resource, to set limits and health checks on.</returns>
    public static IResourceBuilder<AzureBicepResource> AddAlerts(
        this IDistributedApplicationBuilder builder, string name, IResourceBuilder<AzureApplicationInsightsResource> insights)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(insights);

        return builder.AddBicepTemplateString(name, Template())
            .WithParameter("applicationInsightsName", insights.GetOutput("name"))
            .WithParameter("githubRepository", builder.AddParameter($"{name}-github-repository"))
            .WithParameter("githubToken", builder.AddParameter($"{name}-github-token", secret: true));
    }

    /// <summary>
    /// Sets a limit from an Aspire parameter, so each environment sets its own. Without it the rule keeps
    /// its default: 5 percent failed requests, 10 exceptions in five minutes, 1000 ms at the 95th percentile.
    /// </summary>
    /// <param name="alerts">The alerts resource.</param>
    /// <param name="limit">The limit to set.</param>
    /// <param name="value">The parameter that holds it.</param>
    /// <returns><paramref name="alerts"/>, for chaining.</returns>
    public static IResourceBuilder<AzureBicepResource> WithAlertLimit(
        this IResourceBuilder<AzureBicepResource> alerts, AlertLimit limit, IResourceBuilder<ParameterResource> value)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(value);

        return alerts.WithParameter(limit switch
        {
            AlertLimit.FailedRequestPercent => "failedRequestPercent",
            AlertLimit.ExceptionCount => "exceptionCount",
            AlertLimit.P95LatencyMs => "p95LatencyMs",
            _ => throw new ArgumentOutOfRangeException(nameof(limit), limit, "Not an alert limit."),
        }, value);
    }

    /// <summary>Checks each public <c>/health</c> URL from three locations; the Availability rule fires when two fail.</summary>
    /// <param name="alerts">The alerts resource.</param>
    /// <param name="healthUrls">The URLs, one per deployed service.</param>
    /// <returns><paramref name="alerts"/>, for chaining.</returns>
    public static IResourceBuilder<AzureBicepResource> WithHealthChecks(
        this IResourceBuilder<AzureBicepResource> alerts, params string[] healthUrls)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(healthUrls);

        return alerts.WithParameter("healthUrls", new JsonArray([.. healthUrls.Select(url => JsonValue.Create(url))]));
    }

    internal static string Template()
    {
        using var stream = typeof(AppDefaultsAlertsExtensions).Assembly.GetManifestResourceStream(TemplateResource)
            ?? throw new InvalidOperationException($"The package lost its {TemplateResource}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>A limit of the default alert rules that <see cref="AppDefaultsAlertsExtensions.WithAlertLimit"/> sets.</summary>
public enum AlertLimit
{
    /// <summary>The share of 5xx responses, in percent, above which Failed requests fires.</summary>
    FailedRequestPercent,

    /// <summary>The exceptions in five minutes above which Exceptions fires.</summary>
    ExceptionCount,

    /// <summary>The 95th percentile of request time, in milliseconds, above which Latency fires.</summary>
    P95LatencyMs,
}
