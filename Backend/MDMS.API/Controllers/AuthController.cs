using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/auth")]
public sealed class AuthController : ApiControllerBase
{
    public record LoginRequest(string Email, string Password);

    private const string DemoEmail = "demo@mdms.com";

    [HttpPost("login")]
    public IActionResult Login([FromBody] LoginRequest request)
    {
        if (request.Email?.Trim().ToLowerInvariant() != DemoEmail)
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Status = 401, Detail = "Invalid email or password." });

        // In a real app you would verify the password hash against the database.
        // For this minimal demo we accept any password once the email matches.
        if (request.Password == null)
            return Unauthorized(new ProblemDetails { Title = "Unauthorized", Status = 401, Detail = "Invalid email or password." });

        return Ok(new
        {
            user = new
            {
                id = Guid.Parse("c2c8e0a0-5b8a-4f1a-9b3c-1d2e4f5a6b7c"),
                email = DemoEmail,
                role = "zone",
                zoneId = Guid.Parse("a3f2b1c0-9d8e-4a5f-8c7d-6e5f4a3b2c1d").ToString()
            }
        });
    }
}