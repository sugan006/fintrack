using System.ComponentModel.DataAnnotations;

namespace FinTrack.Api.DTOs.Admin;

public class AccessDaysRequest
{
    // Null = use the default from configuration (Access:DefaultAccessDays, 7).
    [Range(1, 90)]
    public int? Days { get; set; }
}