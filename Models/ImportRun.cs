using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class ImportRun {

    public int Id {get; set; }
    public DateTime StartedAt {get; set;} = DateTime.UtcNow;
    public DateTime? FinishedAt {get; set;}
    public int ClientsOk {get; set; }
    public int ClientsErr {get; set;}
    public int DealsOk {get; set;}
    public int DealsErr {get; set;}
    public int AccessIpsOk {get; set;}
    public int AccessIpsErr {get; set;}
    public string Status {get; set;} = "running";
    public List<ImportError> Errors {get; set;} = new();
}