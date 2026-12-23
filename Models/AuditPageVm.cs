namespace MiniCrm.Models;

public class AuditPageVm
{
    public List<AuditLog> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public const int PageSize = 50;
    public int Pages => (int)Math.Ceiling(Total / (double)PageSize);

    public string? Ip { get; set; }
    public string? Q { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}