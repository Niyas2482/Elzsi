namespace Elzsi.Api.DTOs.Workers;

public class SaveTradeDto
{
    public string Name { get; set; } = "";
}

public class TradeDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int WorkerCount { get; set; }     // workers with this trade who have not left
}