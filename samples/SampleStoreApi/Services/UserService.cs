using SampleStoreApi.Models;

namespace SampleStoreApi.Services;

public sealed class UserService
{
    public bool HasEmail(User user)
        => !string.IsNullOrWhiteSpace(user.Email);
}
