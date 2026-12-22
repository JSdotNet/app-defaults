using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;

namespace JSdotNet.AppDefaults.Hosting.Tests;

public sealed class AppDefaultsMonitoringExtensionsTests
{
    [Fact]
    public void A_local_run_adds_nothing_and_leaves_telemetry_on_the_dashboard()
    {
        var builder = DistributedApplication.CreateBuilder();
        var api = builder.AddContainer("api", "example/api");

        var monitoring = builder.AddMonitoring("insights");
        api.WithMonitoring(monitoring);

        Assert.Null(monitoring.Insights);
        Assert.Empty(builder.Resources.OfType<AzureApplicationInsightsResource>());
    }

    [Fact]
    public void A_deployed_app_gets_the_workspace_insights_and_alerts()
    {
        var builder = Hosts.Publishing();
        builder.Configuration["AppDefaults:Monitoring:P95LatencyMs"] = "750";

        var monitoring = builder.AddMonitoring("insights", options => options.Monitoring.HealthUrls.Add("https://orders.example.com/health"));

        Assert.NotNull(monitoring.Insights);
        Assert.Single(builder.Resources.OfType<AzureLogAnalyticsWorkspaceResource>(), r => r.Name == "insights-logs");
        var alerts = Assert.IsType<AzureBicepResource>(monitoring.Alerts!.Resource, exactMatch: false);
        Assert.Equal("750", alerts.Parameters["p95LatencyMs"]);
        Assert.Equal("5", alerts.Parameters["failedRequestPercent"]);
        Assert.True(alerts.Parameters.ContainsKey("healthUrls"));
    }

    [Fact]
    public void With_no_configuration_the_alerts_get_the_team_limits()
    {
        var builder = Hosts.Publishing();

        var alerts = builder.AddMonitoring("insights").Alerts!.Resource;

        Assert.Equal("5", alerts.Parameters["failedRequestPercent"]);
        Assert.Equal("10", alerts.Parameters["exceptionCount"]);
        Assert.Equal("1000", alerts.Parameters["p95LatencyMs"]);
        Assert.Equal("1", alerts.Parameters["dailyCapGb"]);
        Assert.False(alerts.Parameters.ContainsKey("healthUrls"));
    }

    [Fact]
    public void A_project_references_the_insights_when_there_are_any()
    {
        var builder = Hosts.Publishing();
        var api = builder.AddContainer("api", "example/api");

        api.WithMonitoring(builder.AddMonitoring("insights"));

        Assert.NotEmpty(api.Resource.Annotations.OfType<EnvironmentCallbackAnnotation>());
    }
}
