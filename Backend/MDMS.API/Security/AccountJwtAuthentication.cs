using System.Security.Claims;
using System.Text;
using MDMS.API.Controllers;
using MDMS.Application.Common.Interfaces;
using MDMS.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.IdentityModel.Tokens;

namespace MDMS.API.Security;

public static class AccountJwtAuthentication
{
    private static readonly object StaleScope = new();

    public static void AddAccountJwtAuthentication(
        this IServiceCollection services, string signingKey, string issuer, string audience)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    RoleClaimType = ClaimTypes.Role,
                    NameClaimType = ClaimTypes.NameIdentifier,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ValidateAccountAsync,
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        return WriteAccessProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized);
                    },
                    OnForbidden = context =>
                        WriteAccessProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden)
                };
            });
    }

    public static void UseRejectedBearerHandling(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var authorization = context.Request.Headers.Authorization.ToString();
            // Controller read guards may allow anonymous calls in Development. A rejected
            // Bearer credential must never reach those guards as an anonymous request.
            if (RequiresAccount(context.GetEndpoint()) &&
                (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
                 authorization.Equals("Bearer", StringComparison.OrdinalIgnoreCase)))
            {
                var authentication = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
                if (!authentication.Succeeded)
                {
                    var status = context.Items.ContainsKey(StaleScope)
                        ? StatusCodes.Status403Forbidden
                        : StatusCodes.Status401Unauthorized;
                    await WriteAccessProblemAsync(context, status);
                    return;
                }
            }

            await next(context);
        });
    }

    private static bool RequiresAccount(Endpoint? endpoint) =>
        endpoint is not null && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null &&
        (endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null ||
         endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo
             .IsSubclassOf(typeof(ApiControllerBase)) == true);

    private static async Task ValidateAccountAsync(TokenValidatedContext context)
    {
        if (!RequiresAccount(context.HttpContext.GetEndpoint()))
            return;

        var identityClaims = context.Principal!.FindAll(ClaimTypes.NameIdentifier).ToArray();
        // JWT claim mapping maps both the subject and name identifier to NameIdentifier.
        if (!Guid.TryParse(identityClaims.FirstOrDefault()?.Value, out var userId) || userId == Guid.Empty ||
            identityClaims.Any(claim => !Guid.TryParse(claim.Value, out var id) || id != userId))
        {
            context.Fail("Invalid account identity.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var database = services.GetRequiredService<IApplicationDbContext>();
        var executor = services.GetRequiredService<IAsyncQueryableExecutor>();
        var account = await executor.FirstOrDefaultAsync(
            database.Users.Where(user => user.Id == userId)
                .Select(user => new { user.Status, user.Role, user.ZoneId }),
            context.HttpContext.RequestAborted);

        if (account is null || account.Status != UserStatus.Active)
        {
            context.Fail("Account is unavailable.");
            return;
        }

        var roles = context.Principal.FindAll(ClaimTypes.Role).ToArray();
        var zones = context.Principal.FindAll("zoneId").ToArray();
        var zoneMatches = zones.Length == 0
            ? account.ZoneId is null
            : zones.Length == 1 && Guid.TryParse(zones[0].Value, out var zoneId) && zoneId == account.ZoneId;

        if (roles.Length != 1 || roles[0].Value != account.Role.ToString() || !zoneMatches)
        {
            context.HttpContext.Items[StaleScope] = true;
            context.Fail("Account scope has changed.");
        }
    }

    private static Task WriteAccessProblemAsync(HttpContext context, int status)
    {
        var unauthorized = status == StatusCodes.Status401Unauthorized;
        if (unauthorized)
            context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;

        return Results.Problem(
            statusCode: status,
            title: unauthorized ? "Unauthorized" : "Access denied",
            detail: unauthorized ? "A valid access token is required." : "You do not have permission to access this resource.",
            instance: context.Request.Path).ExecuteAsync(context);
    }
}
