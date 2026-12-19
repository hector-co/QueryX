namespace QueryX.Parsing;

internal abstract class FilterSyntax(int position)
{
    public int Position { get; } = position;
}

internal sealed class LogicalSyntax(FilterSyntax left, bool isAnd, FilterSyntax right, int position) : FilterSyntax(position)
{
    public FilterSyntax Left { get; } = left;
    public bool IsAnd { get; } = isAnd;
    public FilterSyntax Right { get; } = right;
}

internal sealed class NotSyntax(FilterSyntax predicate, int position) : FilterSyntax(position)
{
    public FilterSyntax Predicate { get; } = predicate;
}

internal sealed class CollectionSyntax(PathSyntax path, bool all, FilterSyntax predicate) : FilterSyntax(path.Position)
{
    public PathSyntax Path { get; } = path;
    public bool All { get; } = all;
    public FilterSyntax Predicate { get; } = predicate;
}

internal sealed class ComparisonSyntax(PathSyntax path, string op, bool foldCase, OperandSyntax operand) : FilterSyntax(path.Position)
{
    public PathSyntax Path { get; } = path;
    public string Operator { get; } = op;
    public bool FoldCase { get; } = foldCase;
    public OperandSyntax Operand { get; } = operand;
}

internal abstract class OperandSyntax(int position) : FilterSyntax(position) { }

internal sealed class PathSyntax(string name, bool size, int position) : OperandSyntax(position)
{
    public string Name { get; } = name;
    public bool Size { get; } = size;
}

internal enum LiteralKind { String, Number, Boolean, Null }

internal sealed class LiteralSyntax(string text, LiteralKind kind, int position) : OperandSyntax(position)
{
    public string Text { get; } = text;
    public LiteralKind Kind { get; } = kind;
}

internal sealed class ListSyntax(IReadOnlyList<LiteralSyntax> items, int position) : OperandSyntax(position)
{
    public IReadOnlyList<LiteralSyntax> Items { get; } = items;
}