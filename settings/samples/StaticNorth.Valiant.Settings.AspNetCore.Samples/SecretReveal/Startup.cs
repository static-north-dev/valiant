using Microsoft.AspNetCore.Authentication;
using StaticNorth.Valiant.Settings.DependencyInjection;

namespace StaticNorth.Valiant.Settings.AspNetCore.Samples.SecretReveal;

/// <summary>
/// Demonstrates explicit secret reveal through the revealSecrets query parameter.
/// </summary>
public sealed class Startup
{
    public const string Path = "/secret-reveal";
    private const string AuthenticationScheme = "SettingsRevealSample";
    private const string ReadPolicy = "ReadSettings";
    private const string RevealPolicy = "RevealSettingsSecrets";

    public void ConfigureServices(IServiceCollection services)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Samples:AspNetCore:SecretReveal:Name"] = "catalog",
                ["Samples:AspNetCore:SecretReveal:ApiKey"] = "revealable-secret"
            })
            .Build();

        services.AddValiantSettings(configuration);
        services
            .AddAuthentication(AuthenticationScheme)
            .AddScheme<AuthenticationSchemeOptions, SampleSettingsAuthenticationHandler>(AuthenticationScheme, _ => { });
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => policy.RequireAuthenticatedUser().RequireRole("operator", "admin"))
            .AddPolicy(RevealPolicy, policy => policy.RequireRole("admin"));
    }

    public void Configure(IApplicationBuilder app)
    {
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapGet("/", () => Results.Redirect(Path));
            endpoints.MapValiantSettingsUi(options =>
            {
                options.Path = Path;
                options.AuthorizationPolicy = ReadPolicy;
                options.ShowRuntimeValues = true;
                options.AllowSecretReveal = true;
                options.SecretRevealPolicy = RevealPolicy;
            });
        });
    }
}
