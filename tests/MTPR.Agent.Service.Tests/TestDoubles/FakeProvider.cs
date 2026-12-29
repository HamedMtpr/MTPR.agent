using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace MTPR.Agent.Service.Tests.TestDoubles;

/// <summary>
/// A service of a provider that speaks the chat completions of OpenAI and answers every call with the same text, or with the same failure.
/// </summary>
public sealed class FakeProvider : IAsyncDisposable
{
    private readonly WebApplication application;

    private FakeProvider(WebApplication application)
    {
        this.application = application;
    }

    public Uri Address => new(application.Urls.Single() + "/v1/");

    public List<string> Paths { get; } = [];

    public List<string> Authorizations { get; } = [];

    public List<string> Bodies { get; } = [];

    /// <summary>
    /// Gets or sets what happens while a call waits for its answer.
    /// </summary>
    public Func<Task> Meanwhile { get; set; } = () => Task.CompletedTask;

    /// <summary>
    /// Starts a service that answers every call with a text.
    /// </summary>
    public static Task<FakeProvider> StartAsync(string answer) =>
        StartAsync(
            StatusCodes.Status200OK,
            $$$"""
            {"id":"call-1","object":"chat.completion","choices":[{"index":0,"message":{"role":"assistant","content":"{{{answer}}}"},"finish_reason":"stop"}],
             "usage":{"prompt_tokens":10,"completion_tokens":5,"total_tokens":15}}
            """);

    /// <summary>
    /// Starts a service that refuses every call, and repeats the key that it refuses.
    /// </summary>
    public static Task<FakeProvider> StartRefusingAsync(string key) =>
        StartAsync(StatusCodes.Status401Unauthorized, $$$"""{"error":{"message":"Incorrect API key provided: {{{key}}}."}}""");

    /// <summary>
    /// Starts a service that answers every call with a status and a body.
    /// </summary>
    public static async Task<FakeProvider> StartAsync(int status, string body, string contentType = "application/json")
    {
        var builder = WebApplication.CreateEmptyBuilder(new());

        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0));

        FakeProvider provider = new(builder.Build());

        provider.application.Run(async context =>
        {
            using StreamReader reader = new(context.Request.Body, Encoding.UTF8);
            var sent = await reader.ReadToEndAsync(context.RequestAborted);

            lock (provider.Paths)
            {
                provider.Paths.Add(context.Request.Path.ToString());
                provider.Authorizations.Add(context.Request.Headers.Authorization.ToString());
                provider.Bodies.Add(sent);
            }

            await provider.Meanwhile();

            context.Response.StatusCode = status;
            context.Response.ContentType = contentType;
            await context.Response.WriteAsync(body, Encoding.UTF8, context.RequestAborted);
        });

        await provider.application.StartAsync(TestContext.Current.CancellationToken);

        return provider;
    }

    public async ValueTask DisposeAsync()
    {
        await application.StopAsync();
        await application.DisposeAsync();
    }
}
