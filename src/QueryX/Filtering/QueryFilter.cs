using System.Linq.Expressions;
using QueryX.Parsing;

namespace QueryX;

public static class QueryFilter
{
    public static Expression<Func<TEntity, bool>> Create<TEntity>(string filter, QueryProfile<TEntity> profile, FilterLimits? limits = null)
    {
        var parameter = Expression.Parameter(typeof(TEntity), "entity");
        var bound = new FilterBinder(parameter, profile.Resolve).Bind(FilterParser.Parse(filter, limits));
        return Expression.Lambda<Func<TEntity, bool>>(bound, parameter);
    }
}