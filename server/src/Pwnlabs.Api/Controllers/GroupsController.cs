using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Groups;
using Pwnlabs.Application.Groups.Dtos;

namespace Pwnlabs.Api.Controllers;

[Route("api/v1/groups")]
[Authorize(Policies.Teacher)]
public class GroupsController(IGroupService groups) : ApiController
{
    [HttpGet]
    public Task<List<GroupSummary>> GetAll() => groups.GetAllAsync(CurrentUserId);

    [HttpGet("{groupId:guid}")]
    public Task<GroupDetail> Get(Guid groupId) => groups.GetAsync(CurrentUserId, groupId);

    [HttpPost]
    public async Task<ActionResult<GroupDetail>> Create(GroupRequest request) =>
        StatusCode(StatusCodes.Status201Created, await groups.CreateAsync(CurrentUserId, request.Name));

    [HttpPut("{groupId:guid}")]
    public async Task<IActionResult> Rename(Guid groupId, GroupRequest request)
    {
        await groups.RenameAsync(CurrentUserId, groupId, request.Name);
        return NoContent();
    }

    [HttpDelete("{groupId:guid}")]
    public async Task<IActionResult> Delete(Guid groupId)
    {
        await groups.DeleteAsync(CurrentUserId, groupId);
        return NoContent();
    }

    // The answer holds the generated passwords. They cannot be read again later.
    [HttpPost("{groupId:guid}/students")]
    public async Task<ActionResult<List<StudentCredentials>>> AddStudents(Guid groupId, AddStudentsRequest request) =>
        StatusCode(StatusCodes.Status201Created, await groups.AddStudentsAsync(CurrentUserId, groupId, request.Names));

    [HttpPost("{groupId:guid}/students/{studentId:guid}/reset-password")]
    public Task<StudentCredentials> ResetPassword(Guid groupId, Guid studentId) =>
        groups.ResetPasswordAsync(CurrentUserId, groupId, studentId);

    [HttpDelete("{groupId:guid}/students/{studentId:guid}")]
    public async Task<IActionResult> RemoveStudent(Guid groupId, Guid studentId)
    {
        await groups.RemoveStudentAsync(CurrentUserId, groupId, studentId);
        return NoContent();
    }
}
