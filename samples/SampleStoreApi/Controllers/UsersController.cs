using Microsoft.AspNetCore.Mvc;
using SampleStoreApi.Models;

namespace SampleStoreApi.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    [HttpGet("{id}")]
    public ActionResult<User> Get(User? user)
        => user is null ? NotFound() : Ok(user);

    [HttpGet("email/{email}")]
    public ActionResult<User> FindByEmail(string email)
        => string.IsNullOrWhiteSpace(email)
            ? BadRequest()
            : Ok(new User { Email = email });
}
