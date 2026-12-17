using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace StaticNorth.Valiant.Settings.AspNetCore;

/// <summary>
/// Maps ASP.NET Core endpoints for visualizing generated Valiant settings schemas.
/// </summary>
public static class ValiantSettingsUiEndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps the Valiant settings schema UI.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">The route prefix for the UI. Defaults to <c>/_valiant/settings</c>.</param>
    /// <returns>The mapped route group.</returns>
    public static RouteGroupBuilder MapValiantSettingsUi(
        this IEndpointRouteBuilder endpoints,
        string pattern = ValiantSettingsUiOptions.DefaultPath)
    {
        _ = endpoints ?? throw new ArgumentNullException(nameof(endpoints));

        var options = new ValiantSettingsUiOptions
        {
            Path = pattern
        };

        return MapValiantSettingsUiCore(endpoints, options);
    }

    private static RouteGroupBuilder MapValiantSettingsUiCore(
        IEndpointRouteBuilder endpoints,
        ValiantSettingsUiOptions options)
    {
        var authorizationPolicy = options.AuthorizationPolicy;
        var secretRevealPolicy = options.SecretRevealPolicy;
        if (secretRevealPolicy is not null &&
            (string.IsNullOrWhiteSpace(secretRevealPolicy) || string.IsNullOrWhiteSpace(authorizationPolicy)))
        {
            throw new ArgumentException("A secret reveal policy requires a named Settings UI authorization policy.", nameof(options));
        }

        var group = endpoints.MapGroup(NormalizePattern(options.Path));
        if (authorizationPolicy is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(authorizationPolicy);
            group.RequireAuthorization(authorizationPolicy);
        }

        var showRuntimeValues = options.ShowRuntimeValues;
        var allowSecretReveal = showRuntimeValues && options.AllowSecretReveal;
        group.MapGet("", static (HttpContext context) =>
        {
            ApplyResponseHeaders(context.Response.Headers);
            context.Response.Headers.Append("Content-Security-Policy", ValiantSettingsUiPage.ContentSecurityPolicy);

            return Results.Content(ValiantSettingsUiPage.Html, "text/html; charset=utf-8");
        });
        group.MapGet("/schemas", async (HttpContext httpContext, IEnumerable<IValiantSettingsSchemaProvider> providers, IServiceProvider serviceProvider) =>
        {
            ApplyResponseHeaders(httpContext.Response.Headers);
            var revealSecrets = allowSecretReveal &&
                string.Equals(httpContext.Request.Query["revealSecrets"], "true", StringComparison.OrdinalIgnoreCase);

            if (httpContext.Request.Query.TryGetValue("schemaType", out var schemaType))
            {
                if (!showRuntimeValues)
                {
                    return Results.NotFound();
                }

                var section = httpContext.Request.Query["section"].ToString();
                var name = httpContext.Request.Query["name"].ToString();
                var hasAssembly = httpContext.Request.Query.TryGetValue("schemaAssembly", out var schemaAssembly);
                var matches = providers.Select(static provider => provider.Schema)
                    .Where(candidate =>
                        string.Equals(candidate.SettingsType.FullName ?? candidate.SettingsType.Name, schemaType, StringComparison.Ordinal) &&
                        (!hasAssembly || string.Equals(candidate.SettingsType.Assembly.FullName, schemaAssembly, StringComparison.Ordinal)) &&
                        string.Equals(candidate.SectionPath ?? string.Empty, section, StringComparison.Ordinal) &&
                        string.Equals(candidate.Name, name, StringComparison.Ordinal))
                    .DistinctBy(static candidate => candidate.SettingsType)
                    .Take(2)
                    .ToArray();
                if (matches.Length != 1)
                {
                    return Results.NotFound();
                }

                var canRevealSecrets = allowSecretReveal &&
                    (secretRevealPolicy is null || await CanRevealSecretsAsync(httpContext, matches[0], secretRevealPolicy));
                if (revealSecrets && !canRevealSecrets)
                {
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                var runtimeValues = ValiantSettingsRuntimeValueFactory.TryCreate(matches[0], serviceProvider, revealSecrets, out var runtimeValuesError);
                return Results.Json(new { runtimeValues, runtimeValuesError, canRevealSecrets, secretsRevealed = revealSecrets && runtimeValues is not null });
            }

            if (httpContext.Request.Query["schemaOnly"] == "true")
            {
                return Results.Json(new
                {
                    ValiantSettingsSchemaDocumentFactory.Create(providers).Schemas,
                    ShowRuntimeValues = showRuntimeValues,
                    CanRevealSecrets = allowSecretReveal && secretRevealPolicy is null
                });
            }

            if (revealSecrets && secretRevealPolicy is not null)
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            return Results.Json(ValiantSettingsSchemaDocumentFactory.Create(
                providers,
                serviceProvider,
                showRuntimeValues,
                revealSecrets,
                allowSecretReveal && secretRevealPolicy is null));
        });

        return group;
    }

    private static async Task<bool> CanRevealSecretsAsync(HttpContext context, ValiantSettingsSchema schema, string policyName)
    {
        if (!context.User.Identities.Any(static identity => identity.IsAuthenticated))
        {
            return false;
        }

        var policyProvider = context.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await policyProvider.GetPolicyAsync(policyName);
        if (policy is null || policy.AuthenticationSchemes.Count != 0)
        {
            return false;
        }

        var authorization = context.RequestServices.GetRequiredService<IAuthorizationService>();
        var result = await authorization.AuthorizeAsync(context.User, schema, policy.Requirements);

        return result.Succeeded;
    }

    private static void ApplyResponseHeaders(IHeaderDictionary headers)
    {
        headers.CacheControl = "no-store";
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
    }

    /// <summary>
    /// Maps the Valiant settings schema UI with configured options.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="configure">Configures the settings UI endpoint.</param>
    /// <returns>The mapped route group.</returns>
    public static RouteGroupBuilder MapValiantSettingsUi(
        this IEndpointRouteBuilder endpoints,
        Action<ValiantSettingsUiOptions> configure)
    {
        _ = endpoints ?? throw new ArgumentNullException(nameof(endpoints));
        _ = configure ?? throw new ArgumentNullException(nameof(configure));

        var options = new ValiantSettingsUiOptions();
        configure(options);

        return MapValiantSettingsUiCore(endpoints, options);
    }

    private static string NormalizePattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            throw new ArgumentException("The Valiant settings UI route pattern cannot be empty.", nameof(pattern));
        }

        var normalized = pattern.StartsWith('/')
            ? pattern
            : "/" + pattern;

        return normalized.Length > 1
            ? normalized.TrimEnd('/')
            : normalized;
    }
}
