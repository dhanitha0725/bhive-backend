using bhive.api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace bhive.api.Controllers;

[ApiController]
[Authorize(Policy = AuthenticationRegistration.OwnerApi)]
public sealed class IdentityController : ControllerBase
{
    [HttpGet("/me")]
    public IActionResult Get() => Ok(User.GetExternalIdentity());
}
