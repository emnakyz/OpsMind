using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static OpsMind.Api.Tests.SessionRequests;

namespace OpsMind.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class SessionTests(PostgresFixture postgres)
{
    private const string Incidents = "/api/v1/incidents";

    // Everything else needs a session. Adding a line here is a security decision (ADR 0007).
    private static readonly string[] _anonymousEndpoints =
    [
        "* /health/live",
        "* /health/ready",
        "DELETE /api/v1/session",
        "GET /api/v1/session",
        "GET /openapi/{documentName}.json",
        "POST /api/v1/session",
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sign_in_gives_the_user_and_the_same_answer_as_the_session()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();

        using var response = await api.TrySignInAsync(email.ToUpperInvariant(), PostgresFixture.Password);
        var signedIn = await response.Content.ReadAsStringAsync(Cancellation);
        var session = await api.GetJsonAsync(Session, CookieOf(response));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($$$"""{"mode":"Accounts","user":{"displayName":"Ada Test","email":"{{{email}}}","tenantName":"Tenant A"},"explanations":false,"answers":false}""", signedIn);
        Assert.Equal(signedIn, session.GetRawText());
    }

    [Fact]
    public async Task Without_a_session_the_mode_is_visible_and_there_is_no_user()
    {
        await using var api = await postgres.StartApiAsync();

        Assert.Equal("""{"mode":"Accounts","user":null,"explanations":false,"answers":false}""", (await api.GetJsonAsync(Session, cookie: null)).GetRawText());
    }

    [Fact]
    public async Task Every_endpoint_outside_the_list_rejects_a_request_without_a_session()
    {
        // With a model, because some endpoints exist only then.
        await using var api = await postgres.StartApiAsync("--Ai:Endpoint", "http://127.0.0.1:1/v1", "--Ai:Model", "none");
        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.Cast<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"]).Select(method => (Method: method, Endpoint: endpoint)))
            .ToList();
        var names = endpoints.ToLookup(
            item => item.Endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null,
            item => $"{item.Method} /{item.Endpoint.RoutePattern.RawText!.TrimStart('/')}");

        Assert.Equal(_anonymousEndpoints, names[true].Order(StringComparer.Ordinal));
        Assert.Superset(
            new HashSet<string>
            {
                "GET /api/v1/documents/", "POST /api/v1/documents/", "GET /api/v1/documents/{id:guid}/sections", "DELETE /api/v1/documents/{id:guid}", "POST /api/v1/search",
                "POST /api/v1/answers", "GET /api/v1/requests/", "POST /api/v1/requests/", "GET /api/v1/requests/{id:guid}", "PUT /api/v1/requests/{id:guid}/decision",
                "POST /api/v1/requests/{id:guid}/proposal", "POST /api/v1/requests/{id:guid}/plan", "DELETE /api/v1/requests/{id:guid}",
            },
            names[false].ToHashSet());

        foreach (var name in names[false])
        {
            var parts = name.Split(' ');
            var type = parts[1].StartsWith(DocumentRequests.Documents, StringComparison.Ordinal) ? "application/octet-stream" : "application/json";
            using var body = new ByteArrayContent([]) { Headers = { ContentType = new MediaTypeHeaderValue(type) } };
            using var response = await api.SendAsync(
                new HttpMethod(parts[0]), parts[1].Replace("{id}", "INC-2041").Replace("{id:guid}", Guid.NewGuid().ToString()), content: parts[0] is "POST" or "PUT" ? body : null);

            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{name} answered {response.StatusCode}.");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Null(response.Headers.Location);
        }
    }

    [Fact]
    public async Task Session_sees_only_the_incidents_of_its_own_tenant()
    {
        await using var api = await postgres.StartApiAsync();
        var cookieA = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantA));
        var cookieB = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantB));

        var ofA = await IncidentIdsAsync(api, cookieA);
        var ofB = await IncidentIdsAsync(api, cookieB);

        Assert.Contains("INC-2041", ofA);
        Assert.Equal(["INC-3007"], ofB);
        Assert.Empty(ofA.Intersect(ofB));

        foreach (var (cookie, own, foreign) in new[] { (cookieA, ofA, ofB), (cookieB, ofB, ofA) })
        {
            foreach (var resource in new[] { "replay", "turning-points", "analysis?at=2026-12-31T00:00:00Z" })
            {
                foreach (var id in own)
                {
                    Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync($"{Incidents}/{id}/{resource}", cookie));
                }

                foreach (var id in foreign)
                {
                    using var hidden = await api.SendAsync(HttpMethod.Get, $"{Incidents}/{id}/{resource}", cookie);
                    using var missing = await api.SendAsync(HttpMethod.Get, $"{Incidents}/INC-0000/{resource}", cookie);
                    Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
                    Assert.Equal(await BodyWithoutTraceIdAsync(missing), await BodyWithoutTraceIdAsync(hidden));
                }
            }
        }

        // INC-3007 shares its signals with INC-2041 and INC-1873, so a leak between tenants would show here.
        Assert.Contains("INC-1873", await SimilarIdsAsync(api, "INC-2041", cookieA));
        Assert.DoesNotContain("INC-3007", await SimilarIdsAsync(api, "INC-2041", cookieA));
        Assert.Empty(await SimilarIdsAsync(api, "INC-3007", cookieB));
    }

    [Fact]
    public async Task Tenant_in_the_request_is_ignored()
    {
        await using var api = await postgres.StartApiAsync("--Demo:TenantId", PostgresFixture.TenantA.ToString());
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantB));
        api.Client.DefaultRequestHeaders.Add("X-Tenant-Id", PostgresFixture.TenantA.ToString());

        var incidents = await api.GetJsonAsync($"{Incidents}?tenant={PostgresFixture.TenantA}&tenantId={PostgresFixture.TenantA}", cookie);

        Assert.Equal(["INC-3007"], incidents.EnumerateArray().Select(incident => incident.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Copied_cookie_is_worthless_after_sign_out()
    {
        await using var api = await postgres.StartApiAsync();
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        var cookie = await api.SignInAsync(email);
        var otherDevice = await api.SignInAsync(email);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, cookie));

        using var signOut = await api.SendAsync(HttpMethod.Delete, Session, cookie);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", signOut.Headers.GetValues("Set-Cookie").Single());
        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, cookie));
        Assert.Equal(JsonValueKind.Null, (await api.GetJsonAsync(Session, cookie)).GetProperty("user").ValueKind);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, otherDevice));
    }

    [Fact]
    public async Task Sign_out_without_a_session_succeeds()
    {
        await using var api = await postgres.StartApiAsync();

        using var response = await api.SendAsync(HttpMethod.Delete, Session);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task New_sign_in_ends_the_session_it_replaces()
    {
        await using var api = await postgres.StartApiAsync();
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        var first = await api.SignInAsync(email);

        var second = await api.SignInAsync(email, first);

        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, first));
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, second));
    }

    [Theory]
    [InlineData("en", "Sign-in failed. Check your e-mail address and password, or try again later.")]
    [InlineData("tr", "Oturum açılamadı. E-posta adresinizi ve parolanızı kontrol edin veya daha sonra yeniden deneyin.")]
    public async Task Every_failed_sign_in_gives_the_same_answer(string language, string expected)
    {
        var known = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        var locked = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await LockAsync(locked);
        var tenant = await postgres.CreateTenantAsync();
        var ofInactiveTenant = await postgres.CreateUserAsync(tenant);
        await DeactivateAsync(tenant);
        await using var api = await postgres.StartApiAsync();

        foreach (var (email, password) in new (string?, string?)[]
        {
            ("nobody@example.com", PostgresFixture.Password),
            (known, "wrong password"),
            (locked, PostgresFixture.Password),
            (locked, "wrong password"),
            (ofInactiveTenant, PostgresFixture.Password),
            ("nobody\0@example.com", PostgresFixture.Password),
            ("nobody\uFFFE@example.com", PostgresFixture.Password),
            (null, null),
        })
        {
            using var response = await api.TrySignInAsync(email, password, language);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal([language], response.Content.Headers.ContentLanguage);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            var problem = JsonSerializer.Deserialize<JsonElement>(await BodyWithoutTraceIdAsync(response));
            Assert.Equal(["type", "title", "status", "detail"], problem.EnumerateObject().Select(property => property.Name));
            Assert.Equal(expected, problem.GetProperty("detail").GetString());
        }
    }

    // Without the password check for unknown accounts their answer is about twenty times faster, so a factor of three is far from both cases.
    [Fact]
    public async Task Unknown_account_takes_as_long_as_a_wrong_password()
    {
        await using var api = await postgres.StartApiAsync();
        await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantA));

        var unknown = await MedianTimeAsync(() => Task.FromResult($"{Guid.NewGuid():N}@example.com"));
        var wrongPassword = await MedianTimeAsync(() => postgres.CreateUserAsync(PostgresFixture.TenantA));

        Assert.True(unknown > wrongPassword / 3, $"Unknown account: {unknown}, wrong password: {wrongPassword}");

        async Task<TimeSpan> MedianTimeAsync(Func<Task<string>> nextEmail)
        {
            var times = new List<TimeSpan>();
            for (var i = 0; i < 7; i++)
            {
                var email = await nextEmail();
                var start = Stopwatch.GetTimestamp();
                using var response = await api.TrySignInAsync(email, "wrong password");
                times.Add(Stopwatch.GetElapsedTime(start));
            }

            return times.Order().ElementAt(3);
        }
    }

    [Fact]
    public async Task Session_ends_twelve_hours_after_the_sign_in_at_the_latest()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();
        await api.SignInAsync(email);

        Assert.Equal(1, await postgres.ExecuteAsync(
            """
            UPDATE identity."Sessions" SET "ExpiresAtUtc" = "ExpiresAtUtc"
            WHERE "ExpiresAtUtc" BETWEEN now() + interval '11 hours 58 minutes' AND now() + interval '12 hours 1 minute'
              AND "AccountId" = (SELECT "Id" FROM identity."Accounts" WHERE "Email" = $1)
            """,
            email));
    }

    [Fact]
    public async Task Five_failures_lock_the_account_for_fifteen_minutes()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();

        // A success in between starts the count again.
        await FailAsync(api, email, 4);
        await api.SignInAsync(email);
        await FailAsync(api, email, 4);
        await api.SignInAsync(email);

        await FailAsync(api, email, 5);
        await AssertRefusedAsync(api, email);

        Assert.Equal(1, await ShiftLockAsync(email, minutes: 14));
        await AssertRefusedAsync(api, email);
        Assert.Equal(1, await ShiftLockAsync(email, minutes: 1));
        await api.SignInAsync(email);
    }

    // Counting with a read followed by a write loses failures here.
    [Fact]
    public async Task Parallel_failures_are_all_counted()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => FailAsync(api, email, 1)));

        await AssertRefusedAsync(api, email);
    }

    [Fact]
    public async Task Sign_in_has_its_own_strict_rate_limit()
    {
        await using var api = await postgres.StartApiAsync("--RateLimit:SignInsPerMinute", "2");
        await FailAsync(api, "nobody@example.com", 2);

        using var rejected = await api.TrySignInAsync("nobody@example.com", "wrong password");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Session, cookie: null));
    }

    [Theory]
    [InlineData("Production", "__Host-opsmind-session=", true)]
    [InlineData("Development", "opsmind-session=", false)]
    public async Task Cookie_is_protected(string environment, string name, bool secure)
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync("--environment", environment);

        using var response = await api.TrySignInAsync(email, PostgresFixture.Password);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        var attributes = cookie.Split("; ").Skip(1).Order(StringComparer.Ordinal);

        Assert.StartsWith(name, cookie);
        Assert.Equal(secure ? ["httponly", "path=/", "samesite=strict", "secure"] : ["httponly", "path=/", "samesite=strict"], attributes);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Tampered_cookie_is_no_session()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantA));
        var middle = cookie.Length / 2;
        var tampered = cookie[..middle] + (cookie[middle] == 'A' ? 'B' : 'A') + cookie[(middle + 1)..];

        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, cookie));
        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, tampered));
        Assert.Equal(JsonValueKind.Null, (await api.GetJsonAsync(Session, tampered)).GetProperty("user").ValueKind);
    }

    [Fact]
    public async Task Deactivated_tenant_loses_access_at_once_and_for_good()
    {
        var tenant = await postgres.CreateTenantAsync();
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(tenant));
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, cookie));

        await DeactivateAsync(tenant);
        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, cookie));

        await postgres.ExecuteAsync("""UPDATE tenancy."Tenants" SET "IsActive" = true WHERE "Id" = $1""", tenant);
        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, cookie));
    }

    [Theory]
    [InlineData("""UPDATE identity."Accounts" SET "TenantId" = gen_random_uuid() WHERE "Email" = $1""")]
    [InlineData("""UPDATE identity."Sessions" SET "ExpiresAtUtc" = now() WHERE "AccountId" = (SELECT "Id" FROM identity."Accounts" WHERE "Email" = $1)""")]
    [InlineData("""DELETE FROM identity."Accounts" WHERE "Email" = $1""")]
    public async Task Session_ends_with_its_account_or_its_absolute_limit(string change)
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(email);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, cookie));

        Assert.Equal(1, await postgres.ExecuteAsync(change, email));

        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, cookie));
    }

    [Fact]
    public async Task Failed_attempts_of_others_do_not_sign_the_user_out()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(email);

        await FailAsync(api, email, 5);

        await AssertRefusedAsync(api, email);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, cookie));
    }

    [Fact]
    public async Task Use_extends_the_session_and_an_idle_hour_ends_it()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantA));
        var clock = new ShiftedTime();
        api.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme).TimeProvider = clock;

        clock.Shift = TimeSpan.FromMinutes(45);
        using var used = await api.SendAsync(HttpMethod.Get, Incidents, cookie);
        var renewed = CookieOf(used);
        clock.Shift = TimeSpan.FromMinutes(90);

        Assert.Equal(HttpStatusCode.Unauthorized, await api.StatusOfAsync(Incidents, cookie));
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Incidents, renewed));
    }

    [Theory]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("text/plain")]
    [InlineData("text/json")]
    [InlineData(null)]
    public async Task State_changing_request_must_be_json(string? type)
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        await using var api = await postgres.StartApiAsync();
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { email, password = PostgresFixture.Password })));
        content.Headers.TryAddWithoutValidation("Content-Type", type);

        using var response = await api.SendAsync(HttpMethod.Post, Session, content: content);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Log_contains_no_address_password_or_cookie()
    {
        var email = await postgres.CreateUserAsync(PostgresFixture.TenantA);
        var directory = Directory.CreateTempSubdirectory("opsmind-log-");
        var file = Path.Combine(directory.FullName, "log.txt");
        string cookie;

        await using (var api = await postgres.StartApiAsync(
            "--Serilog:MinimumLevel:Default", "Debug", "--Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Debug", "--Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore", "Debug",
            "--Serilog:WriteTo:0:Name", "File", "--Serilog:WriteTo:0:Args:path", file))
        {
            await FailAsync(api, email, 1);
            cookie = await api.SignInAsync(email);
            await api.GetJsonAsync(Session, cookie);
            using var signOut = await api.SendAsync(HttpMethod.Delete, Session, cookie);
        }

        var log = await File.ReadAllTextAsync(file, Cancellation);
        directory.Delete(recursive: true);

        Assert.Contains(Session, log);
        Assert.Contains("Accounts", log);
        Assert.DoesNotContain(email, log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(PostgresFixture.Password, log);
        Assert.DoesNotContain("wrong password", log);
        Assert.DoesNotContain(cookie.Split('=')[1], log);
    }

    private static async Task<List<string?>> IncidentIdsAsync(RunningApi api, string cookie) =>
        [.. (await api.GetJsonAsync(Incidents, cookie)).EnumerateArray().Select(incident => incident.GetProperty("id").GetString())];

    private static async Task<List<string?>> SimilarIdsAsync(RunningApi api, string id, string cookie) =>
        [.. (await api.GetJsonAsync($"{Incidents}/{id}/analysis?at=2026-12-31T00:00:00Z", cookie)).GetProperty("similarIncidents").EnumerateArray().Select(incident => incident.GetProperty("incidentId").GetString())];

    private static async Task FailAsync(RunningApi api, string email, int times)
    {
        for (var i = 0; i < times; i++)
        {
            using var response = await api.TrySignInAsync(email, "wrong password");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static async Task AssertRefusedAsync(RunningApi api, string email)
    {
        using var response = await api.TrySignInAsync(email, PostgresFixture.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<int> LockAsync(string email) =>
        postgres.ExecuteAsync("""UPDATE identity."Accounts" SET "LockoutEnd" = 'infinity' WHERE "Email" = $1""", email);

    private Task<int> ShiftLockAsync(string email, int minutes) =>
        postgres.ExecuteAsync("""UPDATE identity."Accounts" SET "LockoutEnd" = "LockoutEnd" - make_interval(mins => $2) WHERE "Email" = $1""", email, minutes);

    private Task<int> DeactivateAsync(Guid tenant) =>
        postgres.ExecuteAsync("""UPDATE tenancy."Tenants" SET "IsActive" = false WHERE "Id" = $1""", tenant);

    private sealed class ShiftedTime : TimeProvider
    {
        public TimeSpan Shift { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
    }
}
