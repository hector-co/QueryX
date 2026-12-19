using System.Linq.Expressions;

namespace QueryX;

public static class QueryExtensions
{
    public static IQueryable<TEntity> ApplyQuery<TEntity>(this IQueryable<TEntity> source, QueryRequest request,
        QueryProfile<TEntity>? profile = null, Expression<Func<TEntity, bool>>? trustedPredicate = null, FilterLimits? limits = null)
    {
        if (!string.IsNullOrWhiteSpace(request.Filter))
            profile ??= QueryDefaults.Resolve<TEntity>();
        return ApplyFiltersCore(source, request, profile, trustedPredicate, limits);
    }

    public static IQueryable<TEntity> ApplyFilters<TEntity>(this IQueryable<TEntity> source, QueryRequest request,
        QueryProfile<TEntity> profile, Expression<Func<TEntity, bool>>? trustedPredicate = null, FilterLimits? limits = null) =>
        ApplyFiltersCore(source, request, profile, trustedPredicate, limits);

    private static IQueryable<TEntity> ApplyFiltersCore<TEntity>(IQueryable<TEntity> source, QueryRequest request,
        QueryProfile<TEntity>? profile, Expression<Func<TEntity, bool>>? trustedPredicate, FilterLimits? limits)
    {
        if (trustedPredicate is not null)
            source = source.Where(trustedPredicate);
        if (!string.IsNullOrWhiteSpace(request.Filter))
            source = source.Where(QueryFilter.Create(request.Filter!, profile!, limits));
        return source;
    }

    public static IQueryable<TEntity> ApplyOrderingAndPaging<TEntity>(this IQueryable<TEntity> source, QueryRequest request) =>
        ApplyOrderingAndPagingCore(source, request, null, useDefault: true);

    public static IQueryable<TEntity> ApplyOrderingAndPaging<TEntity>(this IQueryable<TEntity> source, QueryRequest request,
        QueryProfile<TEntity> profile) => ApplyOrderingAndPagingCore(source, request, profile, useDefault: false);

    private static IQueryable<TEntity> ApplyOrderingAndPagingCore<TEntity>(IQueryable<TEntity> source, QueryRequest request,
        QueryProfile<TEntity>? profile, bool useDefault)
    {
        var skip = request.Skip;
        var take = request.Take;
        if (skip < 0 || take < 0)
            throw new QueryInputException("Skip and Take cannot be negative");

        var hasOrder = !string.IsNullOrWhiteSpace(request.OrderBy);
        if (!hasOrder && !skip.HasValue && !take.HasValue)
            return source;
        profile ??= useDefault ? QueryDefaults.Resolve<TEntity>() : throw new ArgumentNullException(nameof(profile));

        var ordered = false;
        var unique = false;
        if (hasOrder)
        {
            var parameter = Expression.Parameter(typeof(TEntity), "entity");
            foreach (var token in request.OrderBy!.Split(','))
            {
                var key = token.Trim();
                var descending = key.StartsWith("-", StringComparison.Ordinal);
                var rule = profile.Resolve(descending ? key.Substring(1) : key, true, null);
                var selector = rule.Sort ?? Expression.Lambda(FilterExpressions.ReadPath(parameter, rule.Path), parameter);
                source = Order(source, selector, ordered, descending);
                ordered = true;
                unique |= rule.UniqueSort;
            }
        }

        if ((skip.HasValue || take.HasValue) && !unique)
        {
            var tieBreaker = profile.TieBreaker ?? throw new QueryInputException("Paging requires a deterministic order");
            source = Order(source, tieBreaker, ordered, descending: false);
        }
        if (skip.HasValue)
            source = source.Skip(skip.Value);
        if (take.HasValue)
            source = source.Take(take.Value);
        return source;
    }

    private static IQueryable<TEntity> Order<TEntity>(IQueryable<TEntity> source, LambdaExpression key, bool ordered, bool descending)
    {
        var method = ordered
            ? descending ? nameof(Queryable.ThenByDescending) : nameof(Queryable.ThenBy)
            : descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy);
        var call = Expression.Call(typeof(Queryable), method, new[] { typeof(TEntity), key.ReturnType }, source.Expression, Expression.Quote(key));
        return source.Provider.CreateQuery<TEntity>(call);
    }
}