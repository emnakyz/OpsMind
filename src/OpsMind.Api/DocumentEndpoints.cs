using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Identity;

namespace OpsMind.Api;

/// <summary>Documents of a tenant (ADR 0009). Mapped only with accounts.</summary>
internal static class DocumentEndpoints
{
    public const string UploadRateLimit = "upload";

    // The limit of the server also counts the framing of a chunked body, so it is higher and the file is measured here.
    private const int MaxBodyBytes = DocumentsModule.MaxFileBytes + (2 * 1024 * 1024);

    private const string Route = "/api/v1/documents";

    /// <param name="tenantOf">The tenant of the session. Never read the tenant from the request.</param>
    public static void MapDocumentEndpoints(this WebApplication app, Func<HttpContext, TenantId> tenantOf, IReadOnlyDictionary<Language, Texts> texts)
    {
        var documents = app.MapGroup(Route);
        var slots = TenantSlots.Create(UploadLimits.MaxRunningPerTenant, UploadLimits.MaxRunning);

        documents.MapGet("/", async (HttpContext context, IDocuments store, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            return await AddUploadersAsync(await store.ListAsync(tenant, cancellationToken), tenant, accounts, cancellationToken);
        });

        documents.MapPost("/", async Task<Results<Created<DocumentInfo>, Ok<DocumentInfo>, ProblemHttpResult>> (
            Stream body, [FromHeader(Name = "X-File-Name")] string? fileName, HttpContext context, IDocuments store, IAccounts accounts, CancellationToken cancellationToken) =>
        {
            var tenant = tenantOf(context);
            using var slot = slots.AttemptAcquire(tenant);
            if (!slot.IsAcquired)
            {
                return Problem(ApiTexts.DocumentTooManyUploads, StatusCodes.Status429TooManyRequests);
            }

            if (context.Request.ContentLength > DocumentsModule.MaxFileBytes)
            {
                return Problem(ApiTexts.DocumentTooLarge, StatusCodes.Status413PayloadTooLarge);
            }

            UploadLimits.RequireMinDataRate(context);
            using var content = new MemoryStream();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(UploadLimits.MaxDuration(context));
            try
            {
                await body.CopyToAsync(content, deadline.Token);
            }
            catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
            {
                return Problem(ApiTexts.DocumentTooLarge, StatusCodes.Status413PayloadTooLarge);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested
                && exception is (OperationCanceledException or BadHttpRequestException { StatusCode: StatusCodes.Status408RequestTimeout }))
            {
                return Problem(ApiTexts.DocumentTooSlow, StatusCodes.Status408RequestTimeout);
            }

            if (content.Length > DocumentsModule.MaxFileBytes)
            {
                return Problem(ApiTexts.DocumentTooLarge, StatusCodes.Status413PayloadTooLarge);
            }

            var result = await store.UploadAsync(tenant, context.User.FindUserId(), Uri.UnescapeDataString(fileName ?? ""), content.ToArray(), cancellationToken);
            var document = result.Document is null ? null : (await AddUploadersAsync([result.Document], tenant, accounts, cancellationToken))[0];
            return result.Outcome switch
            {
                UploadOutcome.Created => TypedResults.Created((string?)null, document),
                UploadOutcome.Exists => TypedResults.Ok(document),
                UploadOutcome.InvalidName => Problem(ApiTexts.DocumentInvalidName, StatusCodes.Status400BadRequest),
                UploadOutcome.QuotaExceeded => Problem(ApiTexts.DocumentQuotaExceeded, StatusCodes.Status409Conflict),
                _ => Problem(ApiTexts.DocumentUnsupportedType, StatusCodes.Status415UnsupportedMediaType),
            };

            ProblemHttpResult Problem(string key, int statusCode) => TypedResults.Problem(texts[context.GetLanguage()][key], statusCode: statusCode);
        }).RequireRateLimiting(UploadRateLimit).WithMetadata(new RequestSizeLimitAttribute(MaxBodyBytes));

        documents.MapGet("/{id:guid}/sections", async Task<Results<Ok<IReadOnlyList<DocumentSection>>, NotFound>> (
            Guid id, HttpContext context, IDocuments store, CancellationToken cancellationToken) =>
            await store.GetSectionsAsync(tenantOf(context), id, cancellationToken) is { } sections ? TypedResults.Ok(sections) : TypedResults.NotFound());

        documents.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
            Guid id, HttpContext context, IDocuments store, CancellationToken cancellationToken) =>
            await store.DeleteAsync(tenantOf(context), id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound());
    }

    private static async Task<IReadOnlyList<DocumentInfo>> AddUploadersAsync(
        IReadOnlyList<DocumentInfo> documents, TenantId tenant, IAccounts accounts, CancellationToken cancellationToken)
    {
        var names = await accounts.GetDisplayNamesAsync(tenant, cancellationToken);
        return [.. documents.Select(document => document with { UploadedBy = document.UploaderId is { } id ? names.GetValueOrDefault(id) : null })];
    }

    /// <summary>The one request whose body is a file instead of JSON.</summary>
    public static bool IsUpload(HttpRequest request) =>
        HttpMethods.IsPost(request.Method) && request.Path.StartsWithSegments(Route, out var rest) && rest.Value is null or "" or "/";
}
