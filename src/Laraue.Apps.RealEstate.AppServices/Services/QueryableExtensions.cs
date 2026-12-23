using System.Linq.Expressions;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;

namespace Laraue.Apps.RealEstate.AppServices.Services;

public static class QueryableExtensions
{
    /// <summary>
    /// The flats on sale, each once: a flat with several advertisements is shown and counted by its main one.
    /// </summary>
    public static IQueryable<Advertisement> WhereMainAndShown(this IQueryable<Advertisement> source)
    {
        return source.Where(x => x.ReadyAt != null && x.DeletedAt == null && x.DuplicateOfId == null);
    }

    public static IOrderedQueryable<TSource> OrderBy<TSource, TKey>(
        this IQueryable<TSource> source,
        Expression<Func<TSource, TKey>> keySelector,
        SortOrder sortOrder)
    {
        return sortOrder == SortOrder.Ascending
            ? source.OrderBy(keySelector)
            : source.OrderByDescending(keySelector);
    }
}