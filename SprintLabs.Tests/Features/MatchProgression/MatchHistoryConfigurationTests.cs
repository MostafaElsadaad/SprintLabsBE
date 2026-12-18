using Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Options;

namespace Compass.Tests.Features.MatchProgression;

public class MatchHistoryConfigurationTests
{
    [Fact]
    public async Task Publisher_is_shared_across_dispatch_scopes_and_disposes_without_connecting()
    {
        await using var services = new ServiceCollection().AddInfrastructureServices(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["MatchHistoryBroker:EnvironmentName"] = "test" }).Build()).BuildServiceProvider();
        await using var first = services.CreateAsyncScope();
        await using var second = services.CreateAsyncScope();
        var publisher = first.ServiceProvider.GetRequiredService<Domain.Services.IMatchHistoryEventPublisher>();
        Assert.Same(publisher, second.ServiceProvider.GetRequiredService<Domain.Services.IMatchHistoryEventPublisher>());
        Assert.IsAssignableFrom<IAsyncDisposable>(publisher);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Production")]
    public void Capture_requires_an_explicit_canonical_environment_even_when_publishing_is_disabled(string? environment)
    {
        var settings = new Dictionary<string, string?>();
        if (environment != null) settings["MatchHistoryBroker:EnvironmentName"] = environment;
        using var services = new ServiceCollection().AddInfrastructureServices(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build()).BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<MatchHistoryBrokerOptions>>().Value);
    }

    [Fact]
    public void Explicit_environment_is_used_without_connecting_to_a_database_or_broker()
    {
        using var services = new ServiceCollection().AddInfrastructureServices(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["MatchHistoryBroker:EnvironmentName"] = "production" }).Build()).BuildServiceProvider();
        var options = services.GetRequiredService<IOptions<MatchHistoryBrokerOptions>>().Value;
        Assert.Equal("production", options.EnvironmentName);
        Assert.False(options.Enabled);
    }
}
