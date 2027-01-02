using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Identity;
using OpsMind.Modules.Tenancy;

namespace OpsMind.Api;

/// <param name="User">Null without a session, and always null in the demo.</param>
/// <param name="Explanations">Whether a language model is configured, so that the client can offer to ask it.</param>
/// <param name="Answers">Whether it also answers from documents, which needs accounts.</param>
internal sealed record SessionResponse(SessionMode Mode, SessionUser? User, bool Explanations, bool Answers);

internal sealed record SessionUser(string DisplayName, string Email, string TenantName);

internal sealed record SignInRequest(string? Email, string? Password);

[JsonConverter(typeof(JsonStringEnumConverter<SessionMode>))]
internal enum SessionMode
{
    Demo,
    Accounts,
}

internal static class SessionEndpoints
{
    public const string SignInRateLimit = "sign-in";

    private const string Route = "/api/v1/session";

    public static void MapDemoSessionEndpoints(this WebApplication app, bool model)
    {
        app.MapGet(Route, () => new SessionResponse(SessionMode.Demo, null, Explanations: model, Answers: false));
        app.MapPost(Route, () => TypedResults.NotFound());
        app.MapDelete(Route, () => TypedResults.NoContent());
    }

    public static void MapSessionEndpoints(this WebApplication app, IReadOnlyDictionary<Language, Texts> texts, bool model)
    {
        app.MapGet(Route, async (ClaimsPrincipal user, ITenants tenants, CancellationToken cancellationToken) =>
        {
            var tenantName = user.FindSessionId() is null ? null : await tenants.FindActiveNameAsync(user.GetTenant(), cancellationToken);

            return new SessionResponse(SessionMode.Accounts, tenantName is null
                ? null
                : new SessionUser(user.FindFirstValue(ClaimTypes.Name)!, user.FindFirstValue(ClaimTypes.Email)!, tenantName),
                Explanations: model,
                Answers: model);
        }).AllowAnonymous();

        app.MapPost(Route, async Task<Results<Ok<SessionResponse>, ProblemHttpResult>> (
            SignInRequest request, HttpContext context, IAccounts accounts, ITenants tenants, CancellationToken cancellationToken) =>
        {
            var account = await accounts.CheckPasswordAsync(request.Email ?? "", request.Password ?? "", cancellationToken);
            var tenantName = account is null ? null : await tenants.FindActiveNameAsync(account.TenantId, cancellationToken);

            if (account is null || tenantName is null)
            {
                return TypedResults.Problem(texts[context.GetLanguage()][ApiTexts.SignInFailed], statusCode: StatusCodes.Status401Unauthorized);
            }

            if (context.User.FindSessionId() is { } previous)
            {
                await accounts.EndSessionAsync(previous, cancellationToken);
            }

            await Accounts.SignInAsync(context, await accounts.StartSessionAsync(account.Id, cancellationToken), account);
            return TypedResults.Ok(new SessionResponse(SessionMode.Accounts, new SessionUser(account.DisplayName, account.Email, tenantName), Explanations: model, Answers: model));
        }).AllowAnonymous().RequireRateLimiting(SignInRateLimit);

        app.MapDelete(Route, async (HttpContext context, IAccounts accounts) =>
        {
            if (context.User.FindSessionId() is { } sessionId)
            {
                // Not cancelled when the browser leaves: the session must not survive a sign-out.
                await accounts.EndSessionAsync(sessionId, CancellationToken.None);
            }

            await Accounts.SignOutAsync(context);
            return TypedResults.NoContent();
        }).AllowAnonymous();
    }
}
