namespace QueryX;

public sealed class QueryInputException(string message, int? position = null) : ArgumentException(
    position is null ? message : $"{message} (at position {position})")
{
    public int? Position { get; } = position;
}