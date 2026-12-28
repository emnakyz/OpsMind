using System.Globalization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.Net.Http.Headers;
using OpsMind.BuildingBlocks;

namespace OpsMind.Api;

internal static class RequestLanguage
{
    /// <summary>Negotiates the language from the Accept-Language header alone and states the result on every response that passes here.</summary>
    public static void UseRequestLanguage(this WebApplication app)
    {
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            // Only the language of texts follows the request. Parsing and formatting stay invariant: Turkish would turn 1.5 into 1,5 and "I" into "ı".
            DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo(Language.Default.Code)),
            SupportedCultures = [CultureInfo.InvariantCulture],
            SupportedUICultures = [.. Language.Supported.Select(language => CultureInfo.GetCultureInfo(language.Code))],
            RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()],
        });

        app.Use((context, next) =>
        {
            var language = context.GetLanguage();

            // OnStarting, because the exception handler clears headers that were set before the failure.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.ContentLanguage = language.Code;
                context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
                return Task.CompletedTask;
            });

            return next(context);
        });
    }

    public static Language GetLanguage(this HttpContext context) =>
        Language.Resolve(context.Features.GetRequiredFeature<IRequestCultureFeature>().RequestCulture.UICulture.Name);
}
