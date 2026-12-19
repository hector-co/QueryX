using System.Linq.Expressions;
using System.Reflection;

namespace QueryX;

internal static class FilterExpressions
{
    public static Type Underlying(Type type) => Nullable.GetUnderlyingType(type) ?? type;
    public static bool CanBeNull(Type type) => !type.IsValueType || Underlying(type) != type;
    private static Type NullableType(Type type) => CanBeNull(type) ? type : typeof(Nullable<>).MakeGenericType(type);

    public static Expression Constant(object? value, Type type) => value is null ? Expression.Constant(null, type)
        : ConvertTo(Expression.Constant(value, Underlying(type)), type);

    private static Expression ConvertTo(Expression value, Type type) => value.Type == type ? value : Expression.Convert(value, type);

    public static Expression ReadPath(Expression root, IReadOnlyList<PropertyInfo> path)
    {
        Expression current = root;
        Expression? present = null;
        foreach (var property in path)
        {
            if (current != root && CanBeNull(current.Type))
            {
                var notNull = NotNull(current);
                present = present is null ? notNull : Expression.AndAlso(present, notNull);
            }
            current = Expression.Property(current, property);
        }
        if (present is null)
            return current;
        var resultType = NullableType(current.Type);
        return Expression.Condition(present, ConvertTo(current, resultType), Expression.Constant(null, resultType));
    }

    public static Expression NotNull(Expression value) => CanBeNull(value.Type)
        ? Expression.NotEqual(value, Expression.Constant(null, value.Type)) : Expression.Constant(true);

    public static Expression Membership(Expression value, IEnumerable<Expression> items, bool foldCase)
    {
        var values = items.Select(item => foldCase && item is ConstantExpression { Value: string text }
            ? Expression.Constant(text.ToLowerInvariant()) : item).ToArray();
        if (values.Length == 0)
            return Expression.Constant(false);
        return Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), new[] { value.Type },
            Expression.NewArrayInit(value.Type, values), foldCase ? Fold(value) : value);
    }

    public static Expression Compare(Expression left, Expression right, string op, bool foldCase, int position)
    {
        var substring = op is "=-" or "-=" or "-=-";
        if (substring || foldCase)
        {
            if (left.Type != typeof(string) || right.Type != typeof(string))
                throw new QueryInputException("String comparison requires two strings", position);
            if (foldCase)
            {
                left = Fold(left);
                right = Fold(right);
            }
            if (substring)
            {
                var method = op == "=-" ? nameof(string.StartsWith) : op == "-=" ? nameof(string.EndsWith) : nameof(string.Contains);
                return Expression.AndAlso(Expression.AndAlso(NotNull(left), NotNull(right)),
                    Expression.Call(left, typeof(string).GetMethod(method, new[] { typeof(string) })!, right));
            }
        }

        var type = CommonType(Underlying(left.Type), Underlying(right.Type));
        if (type is null)
            throw new QueryInputException("Incompatible comparison operands", position);
        if (CanBeNull(left.Type) || CanBeNull(right.Type))
            type = NullableType(type);
        left = ConvertTo(left, type);
        right = ConvertTo(right, type);
        var operation = op switch
        {
            "==" => ExpressionType.Equal,
            "!=" => ExpressionType.NotEqual,
            "<" => ExpressionType.LessThan,
            "<=" => ExpressionType.LessThanOrEqual,
            ">" => ExpressionType.GreaterThan,
            ">=" => ExpressionType.GreaterThanOrEqual,
            _ => throw new QueryInputException($"Unsupported operator '{op}'", position)
        };
        var scalar = Underlying(type);
        if (!IsSupportedScalar(scalar))
        {
            if (!type.IsValueType && right is ConstantExpression { Value: null })
            {
                if (operation == ExpressionType.Equal)
                    return Expression.ReferenceEqual(left, right);
                if (operation == ExpressionType.NotEqual)
                    return Expression.ReferenceNotEqual(left, right);
            }
            throw new QueryInputException("Comparison requires scalar operands", position);
        }
        try
        {
            var comparison = Expression.MakeBinary(operation, left, right);
            return operation is ExpressionType.Equal or ExpressionType.NotEqual || !CanBeNull(type)
                ? comparison
                : Expression.AndAlso(Expression.AndAlso(NotNull(left), NotNull(right)), comparison);
        }
        catch (InvalidOperationException) { throw new QueryInputException($"Operator '{op}' is not supported for {scalar.Name}", position); }
    }

    private static Expression Fold(Expression value) => value is ConstantExpression { Value: string text }
        ? Expression.Constant(text.ToLowerInvariant())
        : Expression.Condition(NotNull(value), Expression.Call(value, nameof(string.ToLower), Type.EmptyTypes), Expression.Constant(null, typeof(string)));

    internal static bool IsSupportedScalar(Type type)
    {
        var scalar = Underlying(type);
        return IsNumeric(scalar) || scalar == typeof(string) || scalar == typeof(bool) || scalar.IsEnum ||
            scalar == typeof(Guid) || scalar == typeof(char) || scalar == typeof(DateTime) || scalar == typeof(DateTimeOffset);
    }

    public static bool IsNumeric(Type type) => Floating(type) || Integral(type) || type == typeof(decimal);
    private static bool Floating(Type type) => type == typeof(float) || type == typeof(double);
    private static bool Integral(Type type) => type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
        || type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong);

    private static Type? CommonType(Type left, Type right)
    {
        if (left == right) return left;
        if (!IsNumeric(left) || !IsNumeric(right)) return null;
        if (Floating(left) || Floating(right))
        {
            if (left == typeof(decimal) || right == typeof(decimal) || left == typeof(long) || right == typeof(long) ||
                left == typeof(ulong) || right == typeof(ulong)) return null;
            return typeof(double);
        }
        if (left == typeof(decimal) || right == typeof(decimal) || left == typeof(ulong) || right == typeof(ulong)) return typeof(decimal);
        if (left == typeof(long) || right == typeof(long) || left == typeof(uint) || right == typeof(uint)) return typeof(long);
        return typeof(int);
    }
}