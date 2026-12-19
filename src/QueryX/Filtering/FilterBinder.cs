using System.Linq.Expressions;
using QueryX.Parsing;

namespace QueryX;

internal sealed class FilterBinder(ParameterExpression parameter, Func<string, bool, int?, MemberRule> resolve)
{
    public Expression Bind(FilterSyntax node) => node switch
    {
        LogicalSyntax { IsAnd: true } logical => Expression.AndAlso(Bind(logical.Left), Bind(logical.Right)),
        LogicalSyntax logical => Expression.OrElse(Bind(logical.Left), Bind(logical.Right)),
        NotSyntax not => Expression.Not(Bind(not.Predicate)),
        CollectionSyntax collection => BindCollection(collection),
        PathSyntax path => BindBoolean(path),
        ComparisonSyntax comparison => BindComparison(comparison),
        _ => throw new QueryInputException("Unsupported predicate", node.Position)
    };

    private Expression BindBoolean(PathSyntax path)
    {
        var value = BindPath(path).Value;
        if (FilterExpressions.Underlying(value.Type) != typeof(bool))
            throw new QueryInputException("A bare path must be Boolean", path.Position);
        return Expression.Equal(value, FilterExpressions.Constant(true, value.Type));
    }

    private Expression BindComparison(ComparisonSyntax comparison)
    {
        var rule = resolve(comparison.Path.Name, false, comparison.Path.Position);
        if (rule.Predicate is { } predicate && !comparison.Path.Size)
            return BindCustom(comparison, rule, predicate);
        var left = BindPath(comparison.Path, rule);
        if (comparison.FoldCase && (left.Type != typeof(string) || comparison.Operator is "<" or "<=" or ">" or ">="))
            throw new QueryInputException("Case folding requires a supported string comparison", comparison.Position);

        var converter = comparison.Path.Size ? null : rule.Converter;
        if (comparison.Operand is ListSyntax list)
        {
            var items = list.Items.Select(item => LiteralBinding.Bind(item, left.Type, converter));
            return FilterExpressions.Membership(left, items, comparison.FoldCase);
        }

        var right = comparison.Operand is PathSyntax path ? BindPath(path).Value
            : LiteralBinding.Bind((LiteralSyntax)comparison.Operand, left.Type, converter);
        return FilterExpressions.Compare(left, right, comparison.Operator, comparison.FoldCase, comparison.Operand.Position);
    }

    private (Expression Value, MemberRule Rule) BindPath(PathSyntax path)
    {
        var rule = resolve(path.Name, false, path.Position);
        return (BindPath(path, rule), rule);
    }

    private Expression BindPath(PathSyntax path, MemberRule rule)
    {
        if (rule.Predicate is not null)
            throw new QueryInputException("A custom predicate requires a comparison", path.Position);
        var value = FilterExpressions.ReadPath(parameter, rule.Path);
        if (!path.Size)
        {
            if (rule.Collection is not null)
                throw new QueryInputException("A collection requires a predicate or size operand", path.Position);
            return value;
        }
        if (value.Type == typeof(string))
        {
            var length = Expression.Convert(Expression.Property(value, nameof(string.Length)), typeof(int?));
            return Expression.Condition(FilterExpressions.NotNull(value), length, Expression.Constant(null, typeof(int?)));
        }
        if (rule.Collection is not { } collection)
            throw new QueryInputException("Size requires a string or mapped collection", path.Position);
        var count = Expression.Call(typeof(Enumerable), nameof(Enumerable.Count), new[] { collection.ElementType }, value);
        return Expression.Condition(FilterExpressions.NotNull(value), count, Expression.Constant(0));
    }

    private Expression BindCollection(CollectionSyntax syntax)
    {
        var rule = resolve(syntax.Path.Name, false, syntax.Position);
        if (rule.Collection is not { } collection)
            throw new QueryInputException("Expected a mapped collection", syntax.Position);
        var value = FilterExpressions.ReadPath(parameter, rule.Path);
        var element = Expression.Parameter(collection.ElementType, "element");
        var predicate = Expression.Lambda(new FilterBinder(element, collection.Resolve).Bind(syntax.Predicate), element);
        var call = Expression.Call(typeof(Enumerable), syntax.All ? nameof(Enumerable.All) : nameof(Enumerable.Any),
            new[] { collection.ElementType }, value, predicate);
        var present = FilterExpressions.NotNull(value);
        return syntax.All ? Expression.OrElse(Expression.Not(present), call) : Expression.AndAlso(present, call);
    }

    private Expression BindCustom(ComparisonSyntax comparison, MemberRule rule, PredicateRule predicate)
    {
        var operand = comparison.Operand switch
        {
            PathSyntax path => new QueryOperand(comparison.Operator, comparison.FoldCase, QueryOperandKind.Member, new[] { BindPath(path).Value }),
            ListSyntax list => new QueryOperand(comparison.Operator, comparison.FoldCase, QueryOperandKind.List,
                list.Items.Select(item => LiteralBinding.Bind(item, predicate.ValueType, rule.Converter)).ToArray()),
            LiteralSyntax literal => new QueryOperand(comparison.Operator, comparison.FoldCase, QueryOperandKind.Literal,
                new[] { LiteralBinding.Bind(literal, predicate.ValueType, rule.Converter) }),
            _ => throw new QueryInputException("Unsupported custom operand", comparison.Operand.Position)
        };
        var expression = predicate.Create(operand) ?? throw new QueryInputException("Custom predicate does not support this operand", comparison.Operand.Position);
        return ParameterRebinder.Rebind(expression, parameter);
    }
}