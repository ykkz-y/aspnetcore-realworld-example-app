using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Domain;
using Conduit.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Articles;

public static class ArticleExtensions
{
    public static IQueryable<Article> GetAllData(this DbSet<Article> articles) =>
        articles
            .Include(x => x.Author)
            .Include(x => x.ArticleFavorites)
            .Include(x => x.ArticleTags)
            .AsNoTracking();

    // favorited depends on who is asking; the articles must have ArticleFavorites loaded
    public static async Task SetFavoritedAsync(
        this ConduitContext context,
        IReadOnlyCollection<Article> articles,
        string? currentUsername,
        CancellationToken cancellationToken
    )
    {
        if (currentUsername is null)
        {
            return;
        }

        var personId = await context
            .Persons.Where(x => x.Username == currentUsername)
            .Select(x => (int?)x.PersonId)
            .FirstOrDefaultAsync(cancellationToken);

        foreach (var article in articles)
        {
            article.Favorited = article.ArticleFavorites.Any(x => x.PersonId == personId);
        }
    }
}
