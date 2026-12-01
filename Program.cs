using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NoteKeeping;
using NoteKeeping.Components;
using NoteKeeping.Data;
using NoteKeeping.Models;
using NoteKeeping.Services;

const string ExternalCookieScheme = "External";
const string GoogleScheme = "Google";

static CookieSecurePolicy GetSecureCookiePolicy(IWebHostEnvironment environment)
{
    return environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
}

static bool IsLocalReturnUrl(string? url)
{
    return !string.IsNullOrEmpty(url) &&
        url[0] == '/' &&
        (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) &&
        !url.Contains('\\');
}

static ClaimsPrincipal CreateUserPrincipal(UserAccount user)
{
    var claims = new List<Claim>
    {
        new(ClaimTypes.Name, user.Name),
        new(ClaimTypes.Email, user.Email),
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new("adult-confirmed", user.AgeConfirmed ? "true" : "false")
    };

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    return new ClaimsPrincipal(identity);
}

static DirectoryInfo GetDevelopmentDataProtectionKeyDirectory(
    IConfiguration configuration,
    IWebHostEnvironment environment)
{
    var keyDirectoryPath = configuration["DataProtection:KeysPath"];
    if (string.IsNullOrWhiteSpace(keyDirectoryPath))
    {
        keyDirectoryPath = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "DataProtection-Keys");
    }
    else if (!Path.IsPathRooted(keyDirectoryPath))
    {
        keyDirectoryPath = Path.Combine(environment.ContentRootPath, keyDirectoryPath);
    }

    return new DirectoryInfo(keyDirectoryPath);
}

static (X509Certificate2? Active, X509Certificate2[] Previous) LoadDataProtectionCertificates(
    IConfiguration configuration,
    IWebHostEnvironment environment)
{
    var activeCertificate = LoadDataProtectionCertificate(
        configuration.GetSection("DataProtection:Certificate"),
        environment,
        required: environment.IsProduction(),
        requireCurrentValidity: true);
    var previousCertificates = configuration
        .GetSection("DataProtection:Certificate:Previous")
        .GetChildren()
        .OrderBy(section => section.Key, StringComparer.Ordinal)
        .Select(section => LoadDataProtectionCertificate(
            section,
            environment,
            required: true,
            requireCurrentValidity: false)!)
        .ToArray();

    if (activeCertificate is null && previousCertificates.Length > 0)
    {
        throw new InvalidOperationException(
            "Previous Data Protection certificates require an active DataProtection:Certificate configuration.");
    }

    var certificateThumbprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (activeCertificate is not null)
    {
        certificateThumbprints.Add(activeCertificate.Thumbprint);
    }

    foreach (var previousCertificate in previousCertificates)
    {
        if (!certificateThumbprints.Add(previousCertificate.Thumbprint))
        {
            throw new InvalidOperationException(
                "A Data Protection certificate is configured more than once.");
        }
    }

    return (activeCertificate, previousCertificates);
}

static X509Certificate2? LoadDataProtectionCertificate(
    IConfigurationSection certificateConfiguration,
    IWebHostEnvironment environment,
    bool required,
    bool requireCurrentValidity)
{
    var certificateBase64 = certificateConfiguration["Base64"];
    var certificatePath = certificateConfiguration["Path"];
    var certificatePassword = certificateConfiguration["Password"];
    var hasBase64 = !string.IsNullOrWhiteSpace(certificateBase64);
    var hasPath = !string.IsNullOrWhiteSpace(certificatePath);

    if (hasBase64 && hasPath)
    {
        throw new InvalidOperationException(
            $"Configure only one of {certificateConfiguration.Path}:Base64 or {certificateConfiguration.Path}:Path.");
    }

    if (!hasBase64 && !hasPath)
    {
        if (required)
        {
            throw new InvalidOperationException(
                $"{certificateConfiguration.Path} requires an RSA PFX configured with Base64 or Path, and Password.");
        }

        if (!string.IsNullOrWhiteSpace(certificatePassword))
        {
            throw new InvalidOperationException(
                $"{certificateConfiguration.Path}:Password requires a configured certificate.");
        }

        return null;
    }

    if (string.IsNullOrWhiteSpace(certificatePassword))
    {
        throw new InvalidOperationException(
            $"{certificateConfiguration.Path}:Password is required when a Data Protection certificate is configured.");
    }

    byte[] certificateBytes;
    if (hasBase64)
    {
        try
        {
            certificateBytes = Convert.FromBase64String(certificateBase64!);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                $"{certificateConfiguration.Path}:Base64 must contain a valid base64-encoded PFX certificate.",
                exception);
        }
    }
    else
    {
        var fullPath = Path.IsPathRooted(certificatePath!)
            ? certificatePath!
            : Path.Combine(environment.ContentRootPath, certificatePath!);
        try
        {
            certificateBytes = File.ReadAllBytes(fullPath);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException(
                $"The configured Data Protection certificate file at {fullPath} could not be read.",
                exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new InvalidOperationException(
                $"The configured Data Protection certificate file at {fullPath} could not be accessed.",
                exception);
        }
    }

    try
    {
        var certificate = X509CertificateLoader.LoadPkcs12(
            certificateBytes,
            certificatePassword,
            X509KeyStorageFlags.EphemeralKeySet);
        if (!certificate.HasPrivateKey)
        {
            certificate.Dispose();
            throw new InvalidOperationException(
                $"The PFX configured at {certificateConfiguration.Path} must include its private key.");
        }

        using var rsaPrivateKey = certificate.GetRSAPrivateKey();
        if (rsaPrivateKey is null)
        {
            certificate.Dispose();
            throw new InvalidOperationException(
                $"The certificate configured at {certificateConfiguration.Path} must use an RSA private key.");
        }

        var now = DateTime.UtcNow;
        if (certificate.NotBefore.ToUniversalTime() > now ||
            (requireCurrentValidity && certificate.NotAfter.ToUniversalTime() <= now))
        {
            certificate.Dispose();
            throw new InvalidOperationException(
                $"The certificate configured at {certificateConfiguration.Path} is not valid for its configured role.");
        }

        return certificate;
    }
    catch (CryptographicException exception)
    {
        throw new InvalidOperationException(
            $"The certificate configured at {certificateConfiguration.Path} is invalid or its password is incorrect.",
            exception);
    }
    finally
    {
        CryptographicOperations.ZeroMemory(certificateBytes);
    }
}

string? sqliteImportPath = null;
var applicationArgs = args;
if (args.Length > 0 && args[0] == "--import-sqlite")
{
    if (args.Length != 2 || string.IsNullOrWhiteSpace(args[1]))
    {
        throw new ArgumentException("Usage: --import-sqlite <path-to-sqlite-database>");
    }

    sqliteImportPath = args[1];
    applicationArgs = [];
}

var builder = WebApplication.CreateBuilder(applicationArgs);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Configure the PostgreSQL connection string using ConnectionStrings:DefaultConnection or the ConnectionStrings__DefaultConnection environment variable.");
}

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddDbContextFactory<NoteKeepingDbContext>(options =>
    options.UseNpgsql(connectionString));

var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("NoteKeeping");
if (builder.Environment.IsProduction())
{
    dataProtection.PersistKeysToDbContext<NoteKeepingDbContext>();
}
else
{
    dataProtection.PersistKeysToFileSystem(
        GetDevelopmentDataProtectionKeyDirectory(builder.Configuration, builder.Environment));
}

var dataProtectionCertificates =
    LoadDataProtectionCertificates(builder.Configuration, builder.Environment);
if (dataProtectionCertificates.Active is not null)
{
    dataProtection.ProtectKeysWithCertificate(dataProtectionCertificates.Active);
    dataProtection.UnprotectKeysWithAnyCertificate(
        new[] { dataProtectionCertificates.Active }.Concat(dataProtectionCertificates.Previous).ToArray());
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "NoteKeeping.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = GetSecureCookiePolicy(builder.Environment);
    options.IdleTimeout = TimeSpan.FromMinutes(30);
});
builder.Services.AddScoped<NotebookStorageService>();
builder.Services.AddScoped<NotebookContentSanitizer>();
builder.Services.AddSingleton<NoteTextEncryption>();
builder.Services.AddSingleton<NotebookTitleEncryption>();
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var googleAuthenticationConfigured =
    !string.IsNullOrWhiteSpace(googleClientId) &&
    !string.IsNullOrWhiteSpace(googleClientSecret);

var authenticationBuilder = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme);
authenticationBuilder.AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/login";
    options.Cookie.Name = "NoteKeeping.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = GetSecureCookiePolicy(builder.Environment);
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.Events.OnValidatePrincipal = context =>
    {
        if (!int.TryParse(
                context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier),
                out _))
        {
            context.RejectPrincipal();
        }

        return Task.CompletedTask;
    };
});

if (googleAuthenticationConfigured)
{
    authenticationBuilder.AddCookie(ExternalCookieScheme, options =>
    {
        options.Cookie.Name = "NoteKeeping.External";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = GetSecureCookiePolicy(builder.Environment);
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    });

    authenticationBuilder.AddGoogle(GoogleScheme, options =>
    {
        options.ClientId = googleClientId!;
        options.ClientSecret = googleClientSecret!;
        options.SignInScheme = ExternalCookieScheme;
    });
}

builder.Services.AddAuthorizationCore();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdultConfirmed", policy =>
        policy.RequireClaim("adult-confirmed", "true"));
});
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<ThemeService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = retryAfter.TotalSeconds.ToString("0");
        }

        var redirectPath = context.HttpContext.Request.Path.StartsWithSegments("/suggestions/submit")
            ? "/suggestions?error=rate-limited"
            : "/login?error=rate-limited";
        context.HttpContext.Response.Redirect(redirectPath);
    };

    options.AddPolicy("login", httpContext =>
    {
        var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var forwardedIp = httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedIp))
        {
            remoteIp = forwardedIp.Split(',')[0].Trim();
        }

        return RateLimitPartition.GetFixedWindowLimiter(remoteIp, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(5),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy("suggestions", httpContext =>
    {
        var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(remoteIp, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(15),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

});

var app = builder.Build();

if (dataProtectionCertificates.Active is null)
{
    app.Logger.LogWarning(
        "No Data Protection certificate is configured. Non-Production keys will not be protected with an RSA certificate.");
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<NoteKeepingDbContext>();
    // The DataProtectionKeys table must exist before any protector encrypts or decrypts data.
    dbContext.Database.Migrate();

    if (sqliteImportPath is not null)
    {
        await SqliteToPostgresImporter.ImportAsync(dbContext, sqliteImportPath);
    }

    await NoteTextEncryptionMigration.EncryptLegacyNotesAsync(
        dbContext,
        scope.ServiceProvider.GetRequiredService<NoteTextEncryption>());

    await NotebookTitleEncryptionMigration.EncryptLegacyTitlesAsync(
        dbContext,
        scope.ServiceProvider.GetRequiredService<NotebookTitleEncryption>());

    if (sqliteImportPath is not null)
    {
        return;
    }
}

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value;
    if (!string.IsNullOrEmpty(path) &&
        (path.EndsWith(".db", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith(".sqlite", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith(".db-wal", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith(".db-shm", StringComparison.OrdinalIgnoreCase)))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next();
});

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.UseAntiforgery();

app.MapGet("/auth/google", (IConfiguration configuration) =>
{
    var clientId = configuration["Authentication:Google:ClientId"];
    var clientSecret = configuration["Authentication:Google:ClientSecret"];
    if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
    {
        return Results.Redirect("/login?error=google-not-configured");
    }

    var properties = new AuthenticationProperties
    {
        RedirectUri = "/auth/google-callback"
    };

    return Results.Challenge(properties, [GoogleScheme]);
});

app.MapGet("/auth/google-callback", async (HttpContext httpContext, NoteKeepingDbContext dbContext) =>
{
    var externalResult = await httpContext.AuthenticateAsync(ExternalCookieScheme);
    await httpContext.SignOutAsync(ExternalCookieScheme);

    if (!externalResult.Succeeded || externalResult.Principal is null)
    {
        return Results.Redirect("/login?error=google-failed");
    }

    var email = externalResult.Principal.FindFirstValue(ClaimTypes.Email)
        ?? externalResult.Principal.FindFirstValue("email");
    if (string.IsNullOrWhiteSpace(email))
    {
        return Results.Redirect("/login?error=google-email");
    }

    var normalizedEmail = email.Trim().ToLowerInvariant();
    var user = await dbContext.UserAccounts
        .SingleOrDefaultAsync(account => account.Email.ToLower() == normalizedEmail);

    if (user is null)
    {
        var name = externalResult.Principal.FindFirstValue(ClaimTypes.Name);
        user = new UserAccount
        {
            Name = string.IsNullOrWhiteSpace(name) ? normalizedEmail.Split('@')[0] : name,
            Email = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
            CreatedAt = DateTime.UtcNow,
            AgeConfirmed = false,
            PrivacyPolicyAccepted = false,
            TermsAccepted = false
        };

        dbContext.UserAccounts.Add(user);
        await dbContext.SaveChangesAsync();
    }

    await httpContext.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        CreateUserPrincipal(user),
        new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
        });

    return Results.Redirect("/");
});

app.MapPost("/login", async (
    HttpContext httpContext,
    NoteKeepingDbContext dbContext,
    [FromForm] string email,
    [FromForm] string password,
    [FromForm] string? returnUrl) =>
{
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
    {
        return Results.Redirect("/login?error=missing");
    }

    var normalizedEmail = email.Trim().ToLowerInvariant();
    var user = await dbContext.UserAccounts
        .SingleOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

    if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
    {
        return Results.Redirect("/login?error=invalid");
    }

    await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, CreateUserPrincipal(user), new AuthenticationProperties
    {
        IsPersistent = true,
        ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
    });

    var destination = IsLocalReturnUrl(returnUrl) ? returnUrl! : "/";
    return Results.LocalRedirect(destination);
}).RequireRateLimiting("login");

app.MapPost("/logout", async (HttpContext httpContext) =>
{
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    httpContext.Session.Clear();
    return Results.Redirect("/");
});

app.MapPost("/account/delete", async (
    HttpContext httpContext,
    NoteKeepingDbContext dbContext,
    [FromForm] string confirmation) =>
{
    if (!string.Equals(confirmation, "DELETE", StringComparison.Ordinal))
    {
        return Results.Redirect("/account/delete?error=confirmation");
    }

    var accountIdValue = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(accountIdValue, out var accountId))
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        httpContext.Session.Clear();
        return Results.Redirect("/login");
    }

    var account = await dbContext.UserAccounts.SingleOrDefaultAsync(user => user.Id == accountId);
    if (account is null)
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        httpContext.Session.Clear();
        return Results.Redirect("/login");
    }

    dbContext.UserAccounts.Remove(account);
    await dbContext.SaveChangesAsync();
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    httpContext.Session.Clear();

    return Results.Redirect("/login?deleted=true");
}).RequireAuthorization();

app.MapPost("/account/age-confirmation", async (
    HttpContext httpContext,
    NoteKeepingDbContext dbContext,
    [FromForm] bool confirmed,
    [FromForm] bool privacy,
    [FromForm] bool terms) =>
{
    if (!confirmed || !privacy || !terms)
    {
        return Results.Redirect("/profile?error=confirmation-required");
    }

    var accountIdValue = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(accountIdValue, out var accountId))
    {
        return Results.Redirect("/login");
    }

    var account = await dbContext.UserAccounts.SingleOrDefaultAsync(user => user.Id == accountId);
    if (account is null)
    {
        return Results.Redirect("/login");
    }

    var now = DateTime.UtcNow;
    account.AgeConfirmed = true;
    account.AgeConfirmedAt = now;
    account.PrivacyPolicyAccepted = true;
    account.PrivacyPolicyAcceptedAt = now;
    account.TermsAccepted = true;
    account.TermsAcceptedAt = now;
    await dbContext.SaveChangesAsync();

    await httpContext.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        CreateUserPrincipal(account),
        new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
        });

    return Results.Redirect("/profile");
}).RequireAuthorization();

app.MapPost("/account/privacy-preferences", async (
    HttpContext httpContext,
    NoteKeepingDbContext dbContext,
    [FromForm] bool transfer) =>
{
    var accountIdValue = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(accountIdValue, out var accountId))
    {
        return Results.Redirect("/login");
    }

    var account = await dbContext.UserAccounts.SingleOrDefaultAsync(user => user.Id == accountId);
    if (account is null)
    {
        return Results.Redirect("/login");
    }

    var now = DateTime.UtcNow;
    if (transfer != account.InternationalTransferAcknowledged)
    {
        account.InternationalTransferAcknowledged = transfer;
        account.InternationalTransferAcknowledgedAt = transfer ? now : null;
    }

    await dbContext.SaveChangesAsync();
    return Results.Redirect("/profile?preferencesSaved=true");
}).RequireAuthorization();

app.MapGet("/account/export", async (
    HttpContext httpContext,
    NoteKeepingDbContext dbContext) =>
{
    var accountIdValue = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(accountIdValue, out var accountId))
    {
        return Results.Redirect("/login");
    }

    var account = await dbContext.UserAccounts
        .AsNoTracking()
        .Include(user => user.Notebooks!)
        .ThenInclude(notebook => notebook.Notes)
        .SingleOrDefaultAsync(user => user.Id == accountId);
    if (account is null)
    {
        return Results.Redirect("/login");
    }

    var export = new
    {
        account = new
        {
            account.Name,
            account.Email,
            account.CreatedAt,
            account.AgeConfirmed,
            account.InternationalTransferAcknowledged
        },
        journals = account.Notebooks.Select(notebook => new
        {
            notebook.Title,
            notebook.Date,
            notebook.CurrentPage,
            notebook.TotalPages,
            entries = notebook.Notes.Select(note => new
            {
                note.Text,
                note.Date
            })
        })
    };

    var json = System.Text.Json.JsonSerializer.Serialize(export, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true
    });
    return Results.File(
        System.Text.Encoding.UTF8.GetBytes(json),
        "application/json",
        $"comfidiario-data-export-{DateTime.UtcNow:yyyy-MM-dd}.json");
}).RequireAuthorization();

app.MapPost("/suggestions/submit", async (
    NoteKeepingDbContext dbContext,
    [FromForm] string suggestion) =>
{
    var message = suggestion.Trim();
    if (string.IsNullOrWhiteSpace(message) || message.Length > Suggestion.MaxMessageLength)
    {
        return Results.Redirect("/suggestions?error=invalid");
    }

    dbContext.Suggestions.Add(new Suggestion
    {
        Message = message,
        CreatedAt = DateTime.UtcNow
    });
    await dbContext.SaveChangesAsync();
    return Results.Redirect("/suggestions?submitted=true");
}).RequireRateLimiting("suggestions");

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
