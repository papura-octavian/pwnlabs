using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace Pwnlabs.Api.Controllers;

[ApiController]
public abstract class ApiController : ControllerBase
{
    protected Guid CurrentUserId => Guid.Parse(User.FindFirstValue("sub")!);
}
