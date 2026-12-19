using QueryX.Parsing;

namespace QueryX.Tests;

public class FilterParsingTests
{
    [Fact]
    public void AndBindsBeforeOrAndNegationIsLocal()
    {
        var root = Assert.IsType<LogicalSyntax>(FilterParser.Parse("active; id |= [1, 2] | !(active)"));
        Assert.False(root.IsAnd);
        Assert.True(Assert.IsType<LogicalSyntax>(root.Left).IsAnd);
        Assert.IsType<NotSyntax>(root.Right);
    }

    [Fact]
    public void KeepsDottedPathsAndCollectionScopes()
    {
        var root = Assert.IsType<CollectionSyntax>(FilterParser.Parse("orders*(details(product.stock >= count#))"));
        Assert.True(root.All);
        var details = Assert.IsType<CollectionSyntax>(root.Predicate);
        var comparison = Assert.IsType<ComparisonSyntax>(details.Predicate);
        Assert.Equal(">=", comparison.Operator);
        Assert.Equal("product.stock", comparison.Path.Name);
        Assert.True(Assert.IsType<PathSyntax>(comparison.Operand).Size);
    }

    [Theory]
    [InlineData("name |= ['O''Brien, Jr.', 'A|B']")]
    [InlineData("name |= 'O''Brien, Jr.', 'A|B'")]
    public void ParsesBothListForms(string filter)
    {
        var root = Assert.IsType<ComparisonSyntax>(FilterParser.Parse(filter));
        var list = Assert.IsType<ListSyntax>(root.Operand);
        Assert.Equal("O'Brien, Jr.", list.Items[0].Text);
        Assert.Equal("A|B", list.Items[1].Text);
    }

    [Theory]
    [InlineData("name == 'unclosed", 8)]
    [InlineData("id |= [1,]", 9)]
    [InlineData("active |", 8)]
    public void ReportsOffendingPosition(string filter, int position)
    {
        Assert.Equal(position, Assert.Throws<QueryInputException>(() => FilterParser.Parse(filter)).Position);
    }

    [Fact]
    public void RejectsConfiguredLimits()
    {
        var limits = new FilterLimits(maxLength: 20, maxDepth: 2, maxListSize: 1);
        Assert.Throws<QueryInputException>(() => FilterParser.Parse(new string('a', 21), limits));
        Assert.Throws<QueryInputException>(() => FilterParser.Parse("(((active)))", limits));
        Assert.Throws<QueryInputException>(() => FilterParser.Parse("id |= [1,2]", limits));
    }
}