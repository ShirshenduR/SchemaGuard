using SchemaGuard.Application.Analysis;
using SchemaGuard.Infrastructure.Analysis;
using SchemaGuard.Api.Auth;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using SchemaGuard.Api.Health;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<DashboardAuthService>();

var oidcEnabled = builder.Configuration.GetValue<bool>(
    "Authentication:OpenIdConnect:Enabled");
var connectionString = builder.Configuration.GetConnectionString("SchemaGuard");
var analysisRoot = builder.Configuration["Analysis:AllowedRoot"];
var dataProtectionPath = builder.Configuration["DataProtection:KeysPath"];
if (builder.Environment.IsProduction())
{
    if (!oidcEnabled)
        throw new InvalidOperationException(
            "OpenID Connect must be enabled in Production.");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException(
            "ConnectionStrings:SchemaGuard must be configured in Production.");
    if (string.IsNullOrWhiteSpace(analysisRoot) ||
        !Directory.Exists(analysisRoot))
    {
        throw new InvalidOperationException(
            "Analysis:AllowedRoot must point to an existing workspace directory in Production.");
    }
    if (string.IsNullOrWhiteSpace(dataProtectionPath))
    {
        throw new InvalidOperationException(
            "DataProtection:KeysPath must point to persistent storage in Production.");
    }
    if (!Path.IsPathRooted(analysisRoot))
    {
        throw new InvalidOperationException(
            "Analysis:AllowedRoot must be an absolute path in Production.");
    }
    ValidateOrganizationWorkspaces(
        builder.Configuration.GetSection("Analysis:Organizations"),
        analysisRoot);
}

if (oidcEnabled)
{
    foreach (var key in new[]
             {
                 "Authentication:OpenIdConnect:Authority",
                 "Authentication:OpenIdConnect:ClientId",
                 "Authentication:OpenIdConnect:ClientSecret"
             })
    {
        if (string.IsNullOrWhiteSpace(builder.Configuration[key]))
            throw new InvalidOperationException(
                $"Configuration value '{key}' is required when OpenID Connect is enabled.");
    }

    var authority = builder.Configuration[
        "Authentication:OpenIdConnect:Authority"]!;
    if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri) ||
        authorityUri.Scheme != Uri.UriSchemeHttps)
    {
        throw new InvalidOperationException(
            "The OpenID Connect authority must be an absolute HTTPS URL.");
    }
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultSignInScheme =
            CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = oidcEnabled
            ? OpenIdConnectDefaults.AuthenticationScheme
            : CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.LoginPath = "/auth/login";
        options.AccessDeniedPath = "/auth/access-denied";
        options.Cookie.Name = builder.Environment.IsProduction()
            ? "__Host-SchemaGuard.Auth"
            : "SchemaGuard.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsProduction()
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });

if (oidcEnabled)
{
    builder.Services
        .AddAuthentication()
        .AddOpenIdConnect(options =>
        {
            options.Authority = builder.Configuration[
                "Authentication:OpenIdConnect:Authority"];
            options.ClientId = builder.Configuration[
                "Authentication:OpenIdConnect:ClientId"];
            options.ClientSecret = builder.Configuration[
                "Authentication:OpenIdConnect:ClientSecret"];
            options.SignInScheme =
                CookieAuthenticationDefaults.AuthenticationScheme;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.GetClaimsFromUserInfoEndpoint = true;
            options.RequireHttpsMetadata = true;
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = builder.Configuration[
                    "Authentication:NameClaimType"] ?? "name",
                RoleClaimType = builder.Configuration[
                    "Authentication:RoleClaimType"] ?? "roles",
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true
            };
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.Events.OnTokenValidated = context =>
            {
                if (context.Principal?.Identity is not ClaimsIdentity identity)
                {
                    context.Fail("Identity provider returned no authenticated identity.");
                    return Task.CompletedTask;
                }

                var organizationClaimType = builder.Configuration[
                    "Authentication:OrganizationClaimType"] ?? "tid";
                var organizationId = identity.FindFirst("organization")?.Value
                                     ?? identity.FindFirst(organizationClaimType)?.Value;
                if (string.IsNullOrWhiteSpace(organizationId))
                {
                    context.Fail(
                        $"Identity provider must issue the '{organizationClaimType}' organization claim.");
                    return Task.CompletedTask;
                }

                if (identity.FindFirst("organization") is null)
                    identity.AddClaim(new Claim("organization", organizationId));

                var configuredRoleClaim = builder.Configuration[
                    "Authentication:RoleClaimType"] ?? "roles";
                var roleClaims = identity.FindAll(configuredRoleClaim).ToList();
                var allowedRoles = new HashSet<string>(
                    ["Admin", "Analyst", "Viewer"],
                    StringComparer.OrdinalIgnoreCase);
                var normalizedRoles = roleClaims
                    .Select(claim => MapRole(builder.Configuration, claim.Value))
                    .Select(role => allowedRoles.FirstOrDefault(
                        allowed => string.Equals(
                            allowed,
                            role,
                            StringComparison.OrdinalIgnoreCase)))
                    .Where(role => role is not null)
                    .Select(role => role!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (normalizedRoles.Count == 0)
                {
                    context.Fail(
                        "Identity provider did not grant a SchemaGuard role (Admin, Analyst, or Viewer).");
                    return Task.CompletedTask;
                }

                foreach (var role in normalizedRoles)
                    identity.AddClaim(new Claim(ClaimTypes.Role, role));

                return Task.CompletedTask;
            };
        });
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ViewAnalysis", policy =>
        policy.RequireRole("Admin", "Analyst", "Viewer")
            .RequireClaim("organization"));
    options.AddPolicy("SubmitAnalysis", policy =>
        policy.RequireRole("Admin", "Analyst"));
    options.AddPolicy("ManageUsers", policy =>
        policy.RequireRole("Admin"));
});
if (string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton<IAnalysisRepository, InMemoryAnalysisRepository>();
}
else
{
    builder.Services.AddSingleton<IAnalysisRepository>(
        new PostgresAnalysisRepository(connectionString));
}
builder.Services.AddScoped<IAnalysisService, AnalysisService>();
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("SchemaGuard");
if (!string.IsNullOrWhiteSpace(dataProtectionPath))
{
    Directory.CreateDirectory(dataProtectionPath);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
}
var healthChecks = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(connectionString))
    healthChecks.AddCheck<DatabaseHealthCheck>("postgres", tags: ["ready"]);
var trustedProxies = builder.Configuration
    .GetSection("ForwardedHeaders:KnownProxies")
    .Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;
    foreach (var proxy in trustedProxies)
    {
        if (!System.Net.IPAddress.TryParse(proxy, out var address))
            throw new InvalidOperationException(
                $"Invalid trusted proxy IP address: {proxy}");
        options.KnownProxies.Add(address);
    }
});
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("analysis", limiter =>
    {
        limiter.PermitLimit = 20;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd(
        "Content-Security-Policy",
        "default-src 'self'; style-src 'self' https://cdn.jsdelivr.net; script-src 'self'; font-src 'self' https://cdn.jsdelivr.net data:; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'");
    context.Response.Headers.TryAdd(
        "Permissions-Policy",
        "camera=(), microphone=(), geolocation=()");
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready")
    });

app.Run();

static string MapRole(IConfiguration configuration, string identityRole)
{
    var mappings = configuration.GetSection("Authentication:RoleMappings");
    foreach (var role in new[] { "Admin", "Analyst", "Viewer" })
    {
        if (mappings.GetSection(role).Get<string[]>()?.Contains(
                identityRole,
                StringComparer.OrdinalIgnoreCase) == true)
        {
            return role;
        }
    }

    return identityRole;
}

static void ValidateOrganizationWorkspaces(
    IConfigurationSection organizations,
    string allowedRoot)
{
    var entries = organizations.GetChildren().ToList();
    if (entries.Count == 0)
        throw new InvalidOperationException(
            "At least one Analysis:Organizations workspace mapping is required in Production.");

    var canonicalRoot = Path.GetFullPath(allowedRoot);
    foreach (var entry in entries)
    {
        var organizationId = entry["OrganizationId"];
        var workspace = entry["Root"];
        if (string.IsNullOrWhiteSpace(organizationId) ||
            string.IsNullOrWhiteSpace(workspace) ||
            !Path.IsPathRooted(workspace) ||
            !Directory.Exists(workspace))
        {
            throw new InvalidOperationException(
                "Each Analysis:Organizations entry requires an OrganizationId and an existing absolute Root.");
        }

        var relativePath = Path.GetRelativePath(
            canonicalRoot,
            Path.GetFullPath(workspace));
        if (relativePath != "." &&
            (Path.IsPathRooted(relativePath) ||
             relativePath == ".." ||
             relativePath.StartsWith(
                 $"..{Path.DirectorySeparatorChar}",
                 StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"Workspace for organization '{organizationId}' is outside Analysis:AllowedRoot.");
        }
    }
}
