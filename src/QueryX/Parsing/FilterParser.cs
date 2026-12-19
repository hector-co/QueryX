using Superpower;
using Superpower.Model;
using Superpower.Parsers;
using Superpower.Tokenizers;

namespace QueryX.Parsing;

internal static class FilterParser
{
    private enum Kind { End, Operator, Star, Size, Open, Close, ListOpen, ListClose, And, Or, Comma, Not, String, Number, Identifier }

    private static readonly Tokenizer<Kind> Tokenizer = new TokenizerBuilder<Kind>()
        .Ignore(Span.WhiteSpace)
        .Match(new[] { "==", "!=", ">=", "<=", "|=", "-=-", "=-", "-=", ">", "<" }
            .Select(op => Span.EqualTo(op).Try()).Aggregate((left, right) => left.Or(right)), Kind.Operator)
        .Match(Character.EqualTo('*'), Kind.Star)
        .Match(Character.EqualTo('#'), Kind.Size)
        .Match(Character.EqualTo('('), Kind.Open)
        .Match(Character.EqualTo(')'), Kind.Close)
        .Match(Character.EqualTo('['), Kind.ListOpen)
        .Match(Character.EqualTo(']'), Kind.ListClose)
        .Match(Character.In('&', ';'), Kind.And)
        .Match(Character.EqualTo('|'), Kind.Or)
        .Match(Character.EqualTo(','), Kind.Comma)
        .Match(Character.EqualTo('!'), Kind.Not)
        .Match(QuotedString.SqlStyle, Kind.String)
        .Match(Numerics.Decimal, Kind.Number)
         .Match(from first in Identifier.CStyle
                from rest in Character.EqualTo('.').IgnoreThen(Identifier.CStyle).Many()
                select first, Kind.Identifier, requireDelimiters: true)
        .Build();

    public static FilterSyntax Parse(string text, FilterLimits? limits = null)
    {
        limits ??= new FilterLimits();
        if (text.Length > limits.MaxLength)
            throw new QueryInputException("Filter length exceeds its limit", limits.MaxLength);

        var lexed = Tokenizer.TryTokenize(text);
        if (!lexed.HasValue)
            throw new QueryInputException("Invalid filter token", lexed.ErrorPosition.Absolute);

        var reader = new Reader(lexed.Value.ToArray(), text.Length, limits);
        var result = reader.ReadExpression(0);
        reader.Expect(Kind.End);
        return result;
    }

    private sealed class Reader(Token<Kind>[] tokens, int end, FilterLimits limits)
    {
        private int index;
        private Kind Next => index == tokens.Length ? Kind.End : tokens[index].Kind;
        private int Position => index == tokens.Length ? end : tokens[index].Span.Position.Absolute;

        public FilterSyntax ReadExpression(int depth) => ReadChain(Kind.Or, () => ReadChain(Kind.And, () => ReadPredicate(depth)));

        private FilterSyntax ReadChain(Kind kind, Func<FilterSyntax> read)
        {
            var result = read();
            while (Next == kind)
            {
                var position = Position;
                index++;
                result = new LogicalSyntax(result, kind == Kind.And, read(), position);
            }
            return result;
        }

        private FilterSyntax ReadPredicate(int depth)
        {
            var position = Position;
            if (depth > limits.MaxDepth)
                throw new QueryInputException("Filter nesting exceeds its limit", position);
            if (Take(Kind.Not))
                return new NotSyntax(ReadPredicate(depth + 1), position);
            if (Take(Kind.Open))
                return ReadGroup(depth + 1);

            var path = ReadPath();
            var all = Take(Kind.Star);
            if (all || Next == Kind.Open)
            {
                if (path.Size)
                    throw new QueryInputException("A size operand cannot have a collection predicate", path.Position);
                Expect(Kind.Open);
                return new CollectionSyntax(path, all, ReadGroup(depth + 1));
            }
            if (Next != Kind.Operator)
                return path;

            var op = ReadText(Kind.Operator);
            var foldCase = Take(Kind.Star);
            var operand = op == "|=" ? ReadList() : ReadOperand();
            return new ComparisonSyntax(path, op, foldCase, operand);
        }

        private FilterSyntax ReadGroup(int depth)
        {
            var result = ReadExpression(depth);
            Expect(Kind.Close);
            return result;
        }

        private PathSyntax ReadPath()
        {
            var position = Position;
            var name = ReadText(Kind.Identifier);
            return new PathSyntax(name, Take(Kind.Size), position);
        }

        private OperandSyntax ReadOperand()
        {
            if (Next == Kind.Identifier && !TryKeyword(tokens[index].ToStringValue(), out _))
                return ReadPath();
            return ReadLiteral();
        }

        private ListSyntax ReadList()
        {
            var position = Position;
            var bracketed = Take(Kind.ListOpen);
            var items = new List<LiteralSyntax>();
            if (bracketed && Take(Kind.ListClose))
                return new ListSyntax(items, position);
            do
            {
                if (items.Count == limits.MaxListSize)
                    throw new QueryInputException("Membership list exceeds its size limit", Position);
                items.Add(ReadLiteral());
            } while (Take(Kind.Comma));
            if (bracketed)
                Expect(Kind.ListClose);
            return new ListSyntax(items, position);
        }

        private LiteralSyntax ReadLiteral()
        {
            var position = Position;
            if (Next == Kind.String)
            {
                var text = ReadText(Kind.String);
                return new LiteralSyntax(text.Substring(1, text.Length - 2).Replace("''", "'"), LiteralKind.String, position);
            }
            if (Next == Kind.Number)
                return new LiteralSyntax(ReadText(Kind.Number), LiteralKind.Number, position);
            if (Next == Kind.Identifier && TryKeyword(tokens[index].ToStringValue(), out var keyword))
                return new LiteralSyntax(ReadText(Kind.Identifier), keyword, position);
            throw new QueryInputException("Expected a literal", position);
        }

        private static bool TryKeyword(string text, out LiteralKind keyword)
        {
            keyword = text.Equals("null", StringComparison.OrdinalIgnoreCase) ? LiteralKind.Null : LiteralKind.Boolean;
            return keyword == LiteralKind.Null || text.Equals("true", StringComparison.OrdinalIgnoreCase) || text.Equals("false", StringComparison.OrdinalIgnoreCase);
        }

        private string ReadText(Kind expected)
        {
            Expect(expected);
            return tokens[index - 1].ToStringValue();
        }

        public void Expect(Kind expected)
        {
            if (!Take(expected))
                throw new QueryInputException($"Expected {expected}, found {Next}", Position);
        }

        private bool Take(Kind kind)
        {
            if (Next != kind)
                return false;
            if (kind != Kind.End)
                index++;
            return true;
        }
    }
}