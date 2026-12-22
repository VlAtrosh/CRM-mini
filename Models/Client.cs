using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class Client {

    public int Id {get; set; }

    [Required, MaxLength(200)]
    public string Company {get; set;} = "";

    [Required, MaxLength(200)]
    public string Contact {get; set;} = "";

    [MaxLength(200)]
    public string? Email {get; set;}

    [MaxLength(50)]
    public string? Phone {get; set;}

    [MaxLength(100)]
    public string? City {get; set;}

    [MaxLength(100)]
    public string? Industry {get; set;}

    public List<Deal> Deals {get; set;} = new();

    public List<Note> Notes { get; set; } = new();

}