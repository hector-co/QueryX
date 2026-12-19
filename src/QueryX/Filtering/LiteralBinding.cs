using System.Globalization;
using System.Linq.Expressions;
using System.Text.RegularExpressions;
using QueryX.Parsing;

namespace QueryX;

internal static class LiteralBinding
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private static readonly Regex IsoTimestamp = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?<offset>Z|[+-]\d{2}:\d{2})?$", RegexOptions.CultureInvariant);

    public static Expression Bind(LiteralSyntax literal, Type destination, Func<string?, object?>? converter)
    {
        try
        {
            var value = converter is not null ? converter(literal.Kind == LiteralKind.Null ? null : literal.Text)
                : ConvertLiteral(literal, FilterExpressions.Underlying(destination));
            if (value is null && !FilterExpressions.CanBeNull(destination))
                throw new FormatException();
            return FilterExpressions.Constant(value, destination);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException or InvalidCastException)
        {
            throw new QueryInputException($"Invalid literal for {FilterExpressions.Underlying(destination).Name}", literal.Position);
        }
    }

    private static object? ConvertLiteral(LiteralSyntax literal, Type type)
    {
        if (literal.Kind == LiteralKind.Null)
            return null;
        if (literal.Kind == LiteralKind.Boolean && type == typeof(bool))
            return bool.Parse(literal.Text);
        if (literal.Kind == LiteralKind.String)
        {
            if (type == typeof(string)) return literal.Text;
            if (type == typeof(Guid)) return Guid.Parse(literal.Text);
            if (type == typeof(char) && literal.Text.Length == 1) return literal.Text[0];
            if (type.IsEnum && Enum.GetNames(type).Contains(literal.Text, StringComparer.OrdinalIgnoreCase))
                return Enum.Parse(type, literal.Text, ignoreCase: true);
            if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
                return ConvertDate(literal.Text, type);
        }
        if (literal.Kind == LiteralKind.Number)
        {
            if (type.IsEnum)
                return Enum.ToObject(type, Convert.ChangeType(literal.Text, Enum.GetUnderlyingType(type), Culture));
            if (FilterExpressions.IsNumeric(type))
            {
                var number = Convert.ChangeType(literal.Text, type, Culture);
                if ((number is double d && double.IsInfinity(d)) || (number is float f && float.IsInfinity(f)))
                    throw new OverflowException();
                return number;
            }
        }
        throw new FormatException();
    }

    private static object ConvertDate(string text, Type type)
    {
        if (DateTime.TryParseExact(text, "yyyy-MM-dd", Culture, DateTimeStyles.None, out var date))
            return type == typeof(DateTime) ? (object)date : new DateTimeOffset(date, TimeSpan.Zero);
        var timestamp = IsoTimestamp.Match(text);
        if (!timestamp.Success || (type == typeof(DateTimeOffset) && !timestamp.Groups["offset"].Success))
            throw new FormatException();
        return type == typeof(DateTime) ? (object)DateTime.Parse(text, Culture, DateTimeStyles.RoundtripKind)
            : DateTimeOffset.Parse(text, Culture, DateTimeStyles.None).ToUniversalTime();
    }
}