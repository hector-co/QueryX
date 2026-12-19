using System.Linq.Expressions;

namespace QueryX;

public enum QueryOperandKind { Literal, List, Member }

public sealed class QueryOperand
{
    internal QueryOperand(string op, bool foldCase, QueryOperandKind kind, Expression[] values)
    {
        Operator = op;
        FoldCase = foldCase;
        Kind = kind;
        Values = Array.AsReadOnly(values);
    }

    public string Operator { get; }
    public bool FoldCase { get; }
    public QueryOperandKind Kind { get; }
    public IReadOnlyList<Expression> Values { get; }
}