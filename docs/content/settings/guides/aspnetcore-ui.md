---
title: ASP.NET Core UI
description: Map the built-in settings explorer, JSON schema endpoint, runtime values, and secret reveal controls.
---

# ASP.NET Core UI

`StaticNorth.Valiant.Settings.AspNetCore` provides a settings explorer and a JSON document backed by generated schema providers.

Treat both routes as administrative endpoints. Configure your application's authentication scheme and an authorization policy named `SettingsAdministrators` before building the app. Apply the policy to the returned route group so it covers both routes. Mount the settings routes outside groups marked `AllowAnonymous`.

```csharp
using StaticNorth.Valiant.Settings.AspNetCore;
using StaticNorth.Valiant.Settings.DependencyInjection;

builder.Services.AddValiantSettings(builder.Configuration);

var app = builder.Build();
app.MapValiantSettingsUi()
    .RequireAuthorization("SettingsAdministrators");
```

The default routes are:

| Route | Purpose |
| --- | --- |
| `/_valiant/settings` | Interactive schema explorer |
| `/_valiant/settings/schemas` | Generated schema JSON document |

## Preview schemas during local development

Use this mapping in a local development host to preview the schema without runtime values:

```csharp
if (app.Environment.IsDevelopment())
{
    app.MapValiantSettingsUi();
}
```

## Change the route

```csharp
app.MapValiantSettingsUi(options => options.Path = "/admin/settings")
    .RequireAuthorization("SettingsAdministrators");
```

The JSON endpoint follows the prefix at `/admin/settings/schemas`.

## Show current runtime values

```csharp
app.MapValiantSettingsUi(options =>
{
    options.ShowRuntimeValues = true;
}).RequireAuthorization("SettingsAdministrators");
```

Runtime values come from the host's default `IOptions<TSettings>` instance for each registered schema. With the default Options registration, this instance is cached on first use and does not track configuration reloads. The explorer reports values as unavailable when the host has neither Options configuration for that model nor an explicitly supplied options instance. Runtime values can include defaults and values assigned by configuration or post-configuration. Declared defaults in the property list describe constant initializers.

The explorer loads the schema catalog first and requests values for the selected section when you open its Runtime view. Changing sections or leaving the page clears revealed values from the explorer. A request to `/schemas` without a section selector returns the full document.

## Protect secrets

`[ValiantSecret]` properties are masked. Valiant also masks common sensitive names such as `Password`, `Secret`, `Token`, `ApiKey`, `ClientSecret`, and `ConnectionString`.

Register two named policies in the host to grant read access and secret reveal separately. The explorer shows the Reveal secrets button when the current user can reveal values for the selected schema.

```csharp
app.MapValiantSettingsUi(options =>
{
    options.AuthorizationPolicy = "SettingsAdministrators";
    options.ShowRuntimeValues = true;
    options.AllowSecretReveal = true;
    options.SecretRevealPolicy = "SettingsSecretReaders";
});
```

The group policy authenticates the user. The reveal policy evaluates additional requirements on that user and receives the selected `ValiantSettingsSchema` as its resource. Register the authentication scheme on the group policy or in the host defaults. Define the reveal policy with requirements such as a dedicated role or claim, without specifying an authentication scheme.

With a separate reveal policy configured, `?revealSecrets=true` requires a selected schema and permission to reveal it. Unauthorized and bulk reveal requests return HTTP 403 for callers admitted by the group policy. Existing configurations that enable reveal without a separate policy continue to use the group's authorization for both masked and unmasked responses, including the full document.

Masked secret getters are not evaluated. The generated schema controls runtime projection. Recursive objects beyond the schema boundary become empty objects. Unsupported opaque values and non-finite floating-point values become `null`. Options or getter failures return a generic message so exception text cannot expose credentials. The UI and schema responses use `Cache-Control: no-store`. The UI's Content Security Policy uses hashes for its own script and styles and permits same-origin fetches. If the host adds another policy, allow the UI hashes there as well.

Direct callers of `ValiantSettingsSchemaDocumentFactory.Create` must also enable both `revealSecrets` and `canRevealSecrets` to reveal values.

Run the default UI, custom authorization, runtime-value masking, and explicit
secret-reveal variants from the [Settings sample catalog](../samples.md#aspnet-core-settings).
