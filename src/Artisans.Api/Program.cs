using System.Text;
using System.Text.Json.Serialization;
using Artisans.Api.Auth;
using Artisans.Api.Configuration;
using Artisans.Api.Data;
using Artisans.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ---- Options
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
builder.Services.Configure<OtpOptions>(builder.Configuration.GetSection(OtpOptions.Section));
builder.Services.Configure<UploadOptions>(builder.Configuration.GetSection(UploadOptions.Section));
builder.Services.Configure<AdminSeedOptions>(builder.Configuration.GetSection(AdminSeedOptions.Section));

// Fail fast in production if no strong signing key is configured. (In Development,
// appsettings.Development.json supplies a throwaway key.)
var jwtCheck = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (!builder.Environment.IsDevelopment() && (string.IsNullOrWhiteSpace(jwtCheck.Key) || jwtCheck.Key.Length < 32))
    throw new InvalidOperationException("Jwt:Key must be set to a strong secret (>= 32 chars) outside Development.");

// ---- Database: Postgres in production, SQLite for zero-setup local dev.
var provider = builder.Configuration["Database:Provider"] ?? "Postgres";
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        opt.UseSqlite(builder.Configuration.GetConnectionString("Sqlite") ?? "Data Source=App_Data/artisans.dev.db");
    else
        opt.UseNpgsql(builder.Configuration.GetConnectionString("Postgres"));
});

// ---- Services
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
builder.Services.AddSingleton<ImageProcessor>();
builder.Services.AddScoped<IOtpSender, ConsoleOtpSender>();
builder.Services.AddScoped<OtpService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<CurrentUser>();

builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
// Bind the validation parameters from the SAME IOptions<JwtOptions> the token service signs with,
// resolved after all configuration sources are applied, so the signing and validation keys can't diverge.
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtAccessor) =>
    {
        var o = jwtAccessor.Value;
        var key = string.IsNullOrWhiteSpace(o.Key) ? "dev-only-insecure-signing-key-change-me-0123456789abcdef" : o.Key;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = o.Issuer,
            ValidAudience = o.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// ---- Create/upgrade the schema and seed reference + demo data on startup.
await DatabaseInitializer.InitializeAsync(app);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// The public demo can be looked at but not changed: sign-in codes are shown on screen there, so any
// visitor can open any demo account. Only the built-in demo numbers may sign in, so nobody leaves a real one.
if (app.Configuration.GetValue<bool>("Demo:ViewOnly"))
{
    app.Use(async (ctx, next) =>
    {
        var path = ctx.Request.Path;
        if (path.StartsWithSegments("/api/auth/request-otp") || path.StartsWithSegments("/api/auth/verify-otp"))
        {
            ctx.Request.EnableBuffering(bufferThreshold: 4096, bufferLimit: 4096);
            var body = await new StreamReader(ctx.Request.Body, leaveOpen: true).ReadToEndAsync();
            ctx.Request.Body.Position = 0;
            if (System.Text.RegularExpressions.Regex.IsMatch(body, "\"phone\"\\s*:\\s*\"(?:\\+233|0)20000\\d{4}\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                await next();
                return;
            }
        }
        else if (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method) || HttpMethods.IsOptions(ctx.Request.Method))
        {
            await next();
            return;
        }
        const string why = "This is a view-only demo. Use one of the demo accounts; changes are switched off.";
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { message = why, error = why, title = why, detail = why });
    });
}

app.UseDefaultFiles();   // serves wwwroot/admin/index.html at /admin/
app.UseStaticFiles();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/admin/"));
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

public partial class Program; // exposed for the integration test host
