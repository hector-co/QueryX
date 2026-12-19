namespace QueryX;

public sealed class FilterLimits(int maxLength = 4096, int maxDepth = 32, int maxListSize = 100)
{
    public int MaxLength { get; } = Positive(maxLength, nameof(maxLength));
    public int MaxDepth { get; } = Positive(maxDepth, nameof(maxDepth));
    public int MaxListSize { get; } = Positive(maxListSize, nameof(maxListSize));

    private static int Positive(int value, string name) => value > 0 ? value : throw new ArgumentOutOfRangeException(name);
}