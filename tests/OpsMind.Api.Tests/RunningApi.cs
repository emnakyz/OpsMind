using Microsoft.AspNetCore.Builder;

namespace OpsMind.Api.Tests;

// The real host on a free loopback port: Kestrel limits, middleware order and configuration are the production ones.
internal sealed class RunningApi : IAsyncDisposable
{
    private readonly WebApplication _app;

    private RunningApi(WebApplication app)
    {
        _app = app;
        Client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<RunningApi> StartAsync(Action<WebApplication>? configure = null, params string[] args)
    {
        var app = ApiHost.Build(["--urls", "http://127.0.0.1:0", "--contentRoot", AppContext.BaseDirectory, "--Serilog:MinimumLevel:Default", "Fatal", .. args]);
        configure?.Invoke(app);
        await app.StartAsync(TestContext.Current.CancellationToken);

        return new RunningApi(app);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
