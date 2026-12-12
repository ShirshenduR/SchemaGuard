using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SchemaGuard.Api.Auth;

public sealed class DashboardAuthService
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public DashboardAuthService(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public IReadOnlyList<DashboardUser> GetUsers()
    {
        var configured = _configuration
            .GetSection("DashboardAuth:Users")
            .Get<List<DashboardUser>>();

        if (configured is { Count: > 0 })
            return configured;

        if (_environment.IsDevelopment())
        {
            return
            [
                new DashboardUser(
                    "admin",
                    "admin-demo",
                    "Admin",
                    "Demo Organization"),
                new DashboardUser(
                    "analyst",
                    "analyst-demo",
                    "Analyst",
                    "Demo Organization"),
                new DashboardUser(
                    "viewer",
                    "viewer-demo",
                    "Viewer",
                    "Demo Organization")
            ];
        }

        return [];
    }

    public DashboardUser? Validate(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        var user = GetUsers().FirstOrDefault(candidate =>
            string.Equals(
                candidate.Username,
                username.Trim(),
                StringComparison.OrdinalIgnoreCase));

        if (user is null)
            return null;

        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(user.Password));
        var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(password));

        return CryptographicOperations.FixedTimeEquals(expected, supplied)
            ? user
            : null;
    }

    public IEnumerable<Claim> BuildClaims(DashboardUser user)
    {
        return
        [
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("organization", user.Organization)
        ];
    }
}
