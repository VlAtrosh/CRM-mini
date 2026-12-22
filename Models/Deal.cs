using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class Deal
{
    public int Id {get; set;}

    public int ClientId {get; set;}

    public Client Client { get; set; } = null!;

    [Required, MaxLength()]
    public decimal Amount {get; set;}

    [Required, MaxLength(100)]
    public string Stage {get; set;} = "";

    [Required, MaxLength(100)]
    public DateTime CreatedAt {get; set;}

    [MaxLength(100)]
    public string? Manager {get; set;} = "";

    public List<Note> Notes { get; set; } = new();
}