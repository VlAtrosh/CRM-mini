using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class AuditLog
{
    public long Id { get; set; }

    public DateTime At { get; set; } = DateTime.UtcNow;

    [MaxLength(45)]
    public string Ip { get; set; } = "";

    [MaxLength(20)]
    public string? Role { get; set; }

    [MaxLength(10)]
    public string? Method { get; set; }

    [MaxLength(200)]
    public string? Path { get; set; }

    [Required]
    public string Sql { get; set; } = "";

    public int DurationMs { get; set; }
    public int? Rows { get; set; }
    public bool Success { get; set; } = true;

    [MaxLength(500)]
    public string? Error { get; set; }
}