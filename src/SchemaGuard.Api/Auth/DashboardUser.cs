namespace SchemaGuard.Api.Auth;

public sealed record DashboardUser(
    string Username,
    string Password,
    string Role,
    string Organization);
