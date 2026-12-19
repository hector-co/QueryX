using System.Linq.Expressions;
using System.Reflection;

namespace QueryX;

public sealed class QueryProfile<TEntity>
{
    private readonly Dictionary<string, MemberRule> rules;

    public QueryProfile() : this(new Dictionary<string, MemberRule>(StringComparer.OrdinalIgnoreCase)) { }

    private QueryProfile(Dictionary<string, MemberRule> rules, LambdaExpression? tieBreaker = null)
    {
        this.rules = rules;
        TieBreaker = tieBreaker;
    }

    internal LambdaExpression? TieBreaker { get; }

    internal static QueryProfile<TEntity> CreateConventionProfile()
    {
        var rules = new Dictionary<string, MemberRule>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in typeof(TEntity).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetMethod is not { IsPublic: true } || property.GetIndexParameters().Length != 0 ||
                !FilterExpressions.IsSupportedScalar(property.PropertyType))
                continue;

            rules.Add(property.Name, new MemberRule(new[] { property }, null, allowFilter: true, allowSort: true));
        }
        return new QueryProfile<TEntity>(rules);
    }

    public QueryProfile<TEntity> Map<TValue>(string alias, Expression<Func<TEntity, TValue>> selector,
        Func<string?, TValue>? converter = null, bool allowFilter = true, bool allowSort = true, bool uniqueSort = false) =>
        Add(alias, new MemberRule(ReadPath(selector), converter is null ? null : value => converter(value), allowFilter, allowSort,
            uniqueSort: uniqueSort));

    public QueryProfile<TEntity> MapSort<TKey>(string alias, Expression<Func<TEntity, TKey>> selector, bool unique = false) =>
        Add(alias, new MemberRule(Array.Empty<PropertyInfo>(), null, false, true, sort: selector, uniqueSort: unique));

    public QueryProfile<TEntity> WithSort<TKey>(string alias, Expression<Func<TEntity, TKey>> selector, bool unique = false)
    {
        if (!rules.TryGetValue(alias, out var rule))
            throw new ArgumentException($"Unknown alias '{alias}'.", nameof(alias));
        return Replace(alias, rule.WithSort(selector, unique));
    }

    public QueryProfile<TEntity> WithTieBreaker<TKey>(Expression<Func<TEntity, TKey>> selector) =>
        new(rules, selector ?? throw new ArgumentNullException(nameof(selector)));

    public QueryProfile<TEntity> MapCollection<TElement>(string alias, Expression<Func<TEntity, IEnumerable<TElement>?>> selector,
        QueryProfile<TElement> elements, bool allowFilter = true) =>
        Add(alias, new MemberRule(ReadPath(selector), null, allowFilter, false, new CollectionRule(typeof(TElement), elements.Resolve)));

    public QueryProfile<TEntity> MapPredicate<TValue>(string alias, Func<QueryOperand, Expression<Func<TEntity, bool>>?> factory,
        Func<string?, TValue>? converter = null, bool allowFilter = true) =>
        Add(alias, new MemberRule(Array.Empty<PropertyInfo>(), converter is null ? null : value => converter(value), allowFilter, false,
            predicate: new PredicateRule(typeof(TValue), operand => factory(operand))));

    public QueryProfile<TEntity> WithAccess(string alias, bool? allowFilter = null, bool? allowSort = null)
    {
        if (!rules.TryGetValue(alias, out var rule))
            throw new ArgumentException($"Unknown alias '{alias}'.", nameof(alias));
        return Replace(alias, rule.WithAccess(allowFilter, allowSort));
    }

    private QueryProfile<TEntity> Add(string alias, MemberRule rule)
    {
        if (string.IsNullOrWhiteSpace(alias) || rules.ContainsKey(alias))
            throw new ArgumentException($"Empty or duplicate alias '{alias}'.", nameof(alias));
        return Replace(alias, rule);
    }

    private QueryProfile<TEntity> Replace(string alias, MemberRule rule) =>
        new(new Dictionary<string, MemberRule>(rules, StringComparer.OrdinalIgnoreCase) { [alias] = rule }, TieBreaker);

    internal MemberRule Resolve(string alias, bool sorting, int? position)
    {
        if (!rules.TryGetValue(alias, out var rule) || !(sorting
            ? rule.AllowSort && (rule.Sort is not null || (rule.Collection is null && rule.Predicate is null))
            : rule.AllowFilter && (rule.Path.Length > 0 || rule.Predicate is not null)))
            throw new QueryInputException($"Unknown or prohibited {(sorting ? "sort" : "filter")} path '{alias}'", position);
        return rule;
    }

    private static PropertyInfo[] ReadPath(LambdaExpression selector)
    {
        var path = new Stack<PropertyInfo>();
        Expression? current = selector.Body;
        while (current is MemberExpression member && member.Member is PropertyInfo property &&
               property.GetMethod is { IsPublic: true, IsStatic: false } && property.GetIndexParameters().Length == 0)
        {
            path.Push(property);
            current = member.Expression;
        }
        if (current != selector.Parameters[0] || path.Count == 0)
            throw new ArgumentException("A map must select a public readable property path.", nameof(selector));
        return path.ToArray();
    }
}

internal sealed class MemberRule(PropertyInfo[] path, Func<string?, object?>? converter, bool allowFilter, bool allowSort,
    CollectionRule? collection = null, PredicateRule? predicate = null, LambdaExpression? sort = null, bool uniqueSort = false)
{
    public PropertyInfo[] Path { get; } = path;
    public Func<string?, object?>? Converter { get; } = converter;
    public bool AllowFilter { get; } = allowFilter;
    public bool AllowSort { get; } = allowSort;
    public CollectionRule? Collection { get; } = collection;
    public PredicateRule? Predicate { get; } = predicate;
    public LambdaExpression? Sort { get; } = sort;
    public bool UniqueSort { get; } = uniqueSort;

    public MemberRule WithAccess(bool? filter, bool? sort) => new(Path, Converter, filter ?? AllowFilter, sort ?? AllowSort,
        Collection, Predicate, Sort, UniqueSort);

    public MemberRule WithSort(LambdaExpression sort, bool unique) => new(Path, Converter, AllowFilter, true,
        Collection, Predicate, sort, unique);
}

internal sealed class CollectionRule(Type elementType, Func<string, bool, int?, MemberRule> resolve)
{
    public Type ElementType { get; } = elementType;
    public Func<string, bool, int?, MemberRule> Resolve { get; } = resolve;
}

internal sealed class PredicateRule(Type valueType, Func<QueryOperand, LambdaExpression?> create)
{
    public Type ValueType { get; } = valueType;
    public Func<QueryOperand, LambdaExpression?> Create { get; } = create;
}