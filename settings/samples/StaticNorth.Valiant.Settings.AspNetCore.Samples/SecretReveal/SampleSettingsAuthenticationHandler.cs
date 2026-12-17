using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace StaticNorth.Valiant.Settings.AspNetCore.Samples.SecretReveal;

internal sealed class SampleSettingsAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps ||
            !AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var authorization) ||
            !string.Equals(authorization.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(authorization.Parameter))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        string credentials;
        try
        {
            credentials = Encoding.UTF8.GetString(Convert.FromBase64String(authorization.Parameter));
        }
        catch (FormatException)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid credentials."));
        }

        var separator = credentials.IndexOf(':');
        if (separator <= 0)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid credentials."));
        }

        var userName = credentials[..separator];
        var expectedPassword = userName switch
        {
            "operator" => configuration["SettingsSample:OperatorPassword"],
            "admin" => configuration["SettingsSample:AdminPassword"],
            _ => null
        };
        if (string.IsNullOrEmpty(expectedPassword) ||
            !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(credentials[(separator + 1)..])),
                SHA256.HashData(Encoding.UTF8.GetBytes(expectedPassword))))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid credentials."));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, userName), new Claim(ClaimTypes.Role, userName)], Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Request.IsHttps)
        {
            Response.Headers.WWWAuthenticate = "Basic realm=\"Settings sample\", charset=\"UTF-8\"";
        }

        return base.HandleChallengeAsync(properties);
    }
}
