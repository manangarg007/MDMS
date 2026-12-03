using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using MDMS.API.Middleware;
using MDMS.API.Security;
using MDMS.Application;
using MDMS.Domain.Enums;
using MDMS.Infrastructure;
using MDMS.Infrastructure.Persistence.Seed;
using MDMS.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

var securityOptions = new SecurityOptions();
builder.Configuration.GetSection(SecurityOptions.SectionName).Bind(securityOptions);
builder.Services.AddSingleton(Options.Create(securityOptions));

var configuredJwtKey = builder.Configuration["Jwt:SecretKey"];
string effectiveJwtKey;
if (!string.IsNullOrWhiteSpace(configuredJwtKey) && Encoding.UTF8.GetByteCount(configuredJwtKey) >= 32)
{
    effectiveJwtKey = configuredJwtKey;
}
else if (builder.Environment.IsDevelopment())
{
    // Ephemeral dev-only signing key so local startup works without committing secrets to git.
    effectiveJwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
else
{
    throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 bytes long.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "MDMS.API";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "MDMS.Client";
var jwtExpiryMinutes = int.TryParse(builder.Configuration["Jwt:ExpiryMinutes"], out var exp) ? exp : 480;

builder.Services.AddSingleton(Options.Create(new JwtOptions
{
    SecretKey = effectiveJwtKey,
    Issuer = jwtIssuer,
    Audience = jwtAudience,
    ExpiryMinutes = jwtExpiryMinutes
}));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(effectiveJwtKey)),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("EnterpriseOnly", policy => policy.RequireRole(nameof(UserRole.EnterpriseAdmin)))
    .AddPolicy("ZoneOrEnterprise", policy => policy.RequireRole(nameof(UserRole.ZoneAdmin), nameof(UserRole.EnterpriseAdmin)))
    .AddPolicy("EndUserOnly", policy => policy.RequireRole(nameof(UserRole.EndUser)));

var securityOptions = new SecurityOptions();
builder.Configuration.GetSection(SecurityOptions.SectionName).Bind(securityOptions);
builder.Services.AddSingleton(Options.Create(securityOptions));

var configuredJwtKey = builder.Configuration["Jwt:SecretKey"];
string effectiveJwtKey;
if (!string.IsNullOrWhiteSpace(configuredJwtKey) && Encoding.UTF8.GetByteCount(configuredJwtKey) >= 32)
{
    effectiveJwtKey = configuredJwtKey;
}
else if (builder.Environment.IsDevelopment())
{
    // Ephemeral dev-only signing key so local startup works without committing secrets to git.
    effectiveJwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
else
{
    throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 bytes long.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "MDMS.API";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "MDMS.Client";
var jwtExpiryMinutes = int.TryParse(builder.Configuration["Jwt:ExpiryMinutes"], out var exp) ? exp : 480;

builder.Services.AddSingleton(Options.Create(new JwtOptions
{
    SecretKey = effectiveJwtKey,
    Issuer = jwtIssuer,
    Audience = jwtAudience,
    ExpiryMinutes = jwtExpiryMinutes
}));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(effectiveJwtKey)),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("EnterpriseOnly", policy => policy.RequireRole(nameof(UserRole.EnterpriseAdmin)))
    .AddPolicy("ZoneOrEnterprise", policy => policy.RequireRole(nameof(UserRole.ZoneAdmin), nameof(UserRole.EnterpriseAdmin)))
    .AddPolicy("EndUserOnly", policy => policy.RequireRole(nameof(UserRole.EndUser)));

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    };
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "MDMS API",
        Version = "v1",
        Description = "REST API for Meter Data Management System"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token."
    });
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    // Database initialization is handled separately; skip to avoid pending-model-changes warning.
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
