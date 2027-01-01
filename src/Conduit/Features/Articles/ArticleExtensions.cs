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

    // GET /articles/feed and /articles/drafts would hide articles with these slugs
    private static bool IsReservedSlug(string? slug) => slug is "feed" or "drafts";

    // drafts do not exist for anyone but their author
    public static IQueryable<Article> VisibleTo(
        this IQueryable<Article> articles,
        string? currentUsername
    ) => articles.Where(x => !x.IsDraft || x.Author!.Username == currentUsername);

    // appends -1, -2, ... while the slug is reserved or used by another article
    public static async Task<string?> UniqueSlugAsync(
        this DbSet<Article> articles,
        string? title,
        int? ownArticleId,
        CancellationToken cancellationToken
    )
    {
        var slug = title.GenerateSlug();
        var uniqueSlug = slug;
        for (
            var i = 1;
            IsReservedSlug(uniqueSlug)
                || await articles.AnyAsync(
                    x => x.Slug == uniqueSlug && x.ArticleId != ownArticleId,
                    cancellationToken
                );
            i++
        )
        {
            uniqueSlug = $"{slug}-{i}";
        }

        return uniqueSlug;
    }

    // favorited and author.following depend on who is asking; the articles must have
    // Author and ArticleFavorites loaded
    public static async Task SetViewerStateAsync(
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

        await context.SetFollowingAsync(
            articles.Select(x => x.Author),
            currentUsername,
            cancellationToken
        );
    }

    public static async Task SetFollowingAsync(
        this ConduitContext context,
        IEnumerable<Person?> authors,
        string? currentUsername,
        CancellationToken cancellationToken
    )
    {
        if (currentUsername is null)
        {
            return;
        }

        var followedIds = await context
            .FollowedPeople.Where(x => x.Observer!.Username == currentUsername)
            .Select(x => x.TargetId)
            .ToListAsync(cancellationToken);

        foreach (var author in authors)
        {
            author?.IsFollowedByCurrentUser = followedIds.Contains(author.PersonId);
        }
    }
}
