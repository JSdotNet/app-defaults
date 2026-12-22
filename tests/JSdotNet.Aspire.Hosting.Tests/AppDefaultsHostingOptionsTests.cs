using Aspire.Hosting;

namespace JSdotNet.AppDefaults.Hosting.Tests;

public sealed class AppDefaultsHostingOptionsTests
{
    [Fact]
    public void With_no_configuration_every_option_keeps_the_team_default()
    {
        var builder = DistributedApplication.CreateBuilder();

        var options = AppDefaultsHostingOptions.Read(builder, configure: null);

        Assert.Equal(LocalDatabase.Container, options.LocalDatabase);
        Assert.False(options.Monitoring.ProvisionWhenRunning);
        Assert.Equal(30, options.Monitoring.RetentionDays);
        Assert.Equal(1, options.Monitoring.DailyCapGb);
        Assert.Equal(5, options.Monitoring.FailedRequestPercent);
        Assert.Equal(10, options.Monitoring.ExceptionCount);
        Assert.Equal(1000, options.Monitoring.P95LatencyMs);
        Assert.Empty(options.Monitoring.HealthUrls);
    }

    [Fact]
    public void A_partial_section_overrides_only_what_it_sets()
    {
        var builder = DistributedApplication.CreateBuilder();
        builder.Configuration["AppDefaults:Monitoring:RetentionDays"] = "90";

        var options = AppDefaultsHostingOptions.Read(builder, configure: null);

        Assert.Equal(90, options.Monitoring.RetentionDays);
        Assert.Equal(1, options.Monitoring.DailyCapGb);
        Assert.Equal(LocalDatabase.Container, options.LocalDatabase);
    }

    [Fact]
    public void Code_overrides_configuration()
    {
        var builder = DistributedApplication.CreateBuilder();
        builder.Configuration["AppDefaults:LocalDatabase"] = "Instance";

        var options = AppDefaultsHostingOptions.Read(builder, o => o.LocalDatabase = LocalDatabase.Container);

        Assert.Equal(LocalDatabase.Container, options.LocalDatabase);
    }
}
