using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class AccessIp {
    public int Id {get; set;}

    [Required, MaxLength(100)]
    public string Ip {get; set;} = "";

    [Required, MaxLength(100)]
    public string Role {get; set;} = "";

    public string? Device {get; set; } = "";

    public string? Comment {get; set;} = "";

    
    public int? TtlHours { get; set; }
    public DateTime? TtlUntil { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

}