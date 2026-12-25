namespace MiniCrm.Models;

public class FunnelStageStat
{
    public string Stage { get; set; } = "";
    public int Count { get; set; }
    public decimal TotalValue { get; set; }
}

public class FunnelVm
{
    public List<FunnelStageStat> Stages { get; set; } = new();
    public int TotalDeals { get; set; }
    public decimal TotalValue { get; set; }
}