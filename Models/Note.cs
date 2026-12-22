using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class Note
{
    public int Id { get; set; }

    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public int? DealId { get; set; }
    public Deal? Deal { get; set; }

    [Required, MaxLength(2000)]
    public string Text { get; set; } = "";

    [MaxLength(45)]
    public string AuthorIp { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}