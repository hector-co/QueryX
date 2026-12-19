namespace QueryX;

public sealed class QueryRequest
{
    public string? Filter { get; set; }
    public string? OrderBy { get; set; }
    public int? Skip { get; set; }
    public int? Take { get; set; }
}