using System.ComponentModel.DataAnnotations;

namespace MiniCrm.Models;

public class ImportError {
    public long Id {get; set;}
    public int RunId {get; set; }
    public ImportRun Run {get; set; } = null!;
    public string Sheet {get; set;} = "";
    public int RowNum {get ; set; }
    public string Message {get; set;} = "";
}