using System.ComponentModel.DataAnnotations;

namespace Pwnlabs.Application.Groups.Dtos;

public record GroupRequest
{
    [Required]
    [StringLength(60, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;
}

public record AddStudentsRequest
{
    // One full name per student, as in the class list.
    [Required]
    [MinLength(1)]
    [MaxLength(200)]
    public List<string> Names { get; init; } = [];
}

public record GroupSummary(Guid Id, string Name, string ClassCode, int StudentCount);

public record GroupDetail(Guid Id, string Name, string ClassCode, List<StudentResponse> Students);

public record StudentResponse(Guid Id, string FullName, string Username, bool HasChangedPassword, DateTime? LastLoginAt);

/// <summary>Returned once, when the password is generated. Only its hash is stored.</summary>
public record StudentCredentials(Guid Id, string FullName, string Username, string Password);
