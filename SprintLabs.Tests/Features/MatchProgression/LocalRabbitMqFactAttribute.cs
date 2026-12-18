namespace Compass.Tests.Features.MatchProgression;

public sealed class LocalRabbitMqFactAttribute : FactAttribute
{
    public LocalRabbitMqFactAttribute()
    {
        var configured = Environment.GetEnvironmentVariable("SPRINTLAB_TEST_AMQP_URI");
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) || !uri.IsLoopback ||
            uri.AbsolutePath != "/match-history-test")
            Skip = "Requires an explicitly configured loopback RabbitMQ match-history-test vhost.";
    }
}
