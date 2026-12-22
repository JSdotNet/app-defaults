using System.Text.Json.Nodes;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace JSdotNet.Aspire.Hosting.Tests;

public sealed class AppDefaultsAlertsExtensionsTests
{
    [Fact]
    public void AddAlerts_DeploysTheShippedRulesOverApplicationInsights()
    {
        var builder = DistributedApplication.CreateBuilder();
        var insights = builder.AddAzureApplicationInsights("insights");

        var alerts = builder.AddAlerts("alerts", insights);

        var template = alerts.Resource.GetBicepTemplateString();
        Assert.Contains("Microsoft.Insights/scheduledQueryRules", template, StringComparison.Ordinal);
        Assert.Contains("Microsoft.Logic/workflows", template, StringComparison.Ordinal);
        Assert.Contains($"dispatchEvent = '{AppDefaultsAlertsExtensions.DispatchEvent}'", template, StringComparison.Ordinal);
        Assert.Equal(
            ["applicationInsightsName", "githubRepository", "githubToken"],
            alerts.Resource.Parameters.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AddAlerts_AddsTheRepositoryAndASecretToken()
    {
        var builder = DistributedApplication.CreateBuilder();

        builder.AddAlerts("alerts", builder.AddAzureApplicationInsights("insights"));

        var parameters = builder.Resources.OfType<ParameterResource>().ToDictionary(parameter => parameter.Name);
        Assert.False(parameters["alerts-github-repository"].Secret);
        Assert.True(parameters["alerts-github-token"].Secret);
    }

    [Fact]
    public void WithAlertLimit_AndWithHealthChecks_SetTheirParameters()
    {
        var builder = DistributedApplication.CreateBuilder();
        var alerts = builder.AddAlerts("alerts", builder.AddAzureApplicationInsights("insights"));

        alerts
            .WithAlertLimit(AlertLimit.P95LatencyMs, builder.AddParameter("alert-p95-latency-ms"))
            .WithHealthChecks("https://orders.example.com/health");

        Assert.IsType<ParameterResource>(alerts.Resource.Parameters["p95LatencyMs"]);
        var urls = Assert.IsAssignableFrom<JsonArray>(alerts.Resource.Parameters["healthUrls"]);
        Assert.Equal("https://orders.example.com/health", Assert.Single(urls)!.GetValue<string>());
    }

    [Fact]
    public void AddAlerts_RejectsANullBuilderOrInsights()
    {
        var builder = DistributedApplication.CreateBuilder();

        Assert.Throws<ArgumentNullException>(() =>
            AppDefaultsAlertsExtensions.AddAlerts(null!, "alerts", builder.AddAzureApplicationInsights("insights")));
        Assert.Throws<ArgumentNullException>(() => builder.AddAlerts("alerts", null!));
    }
}
