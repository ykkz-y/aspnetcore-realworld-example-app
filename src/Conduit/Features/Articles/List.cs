using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Articles;

public class List
{
    public record Query(
        string? Tag,
        string? Author,
        string? FavoritedUsername,
        int? Limit,
        int? Offset,
        bool IsFeed = false,
        bool IsDraftList = false,
        bool IsBookmarkList = false
    ) : IRequest<ArticlesEnvelope>;

    public class QueryHandler(ConduitContext context, ICurrentUserAccessor currentUserAccessor)
        : IRequestHandler<Query, ArticlesEnvelope>
    {
        public async ValueTask<ArticlesEnvelope> Handle(
            Query message,
            CancellationToken cancellationToken
        )
        {
            var queryable = context.Articles.GetAllData();

            // lists contain published articles, except the list of the current user's drafts
            if (message.IsDraftList)
            {
                var username = currentUserAccessor.GetCurrentUsername();
                queryable = queryable.Where(x => x.IsDraft && x.Author!.Username == username);
            }
            else if (message.IsBookmarkList)
            {
                // an article that went back to draft stays hidden from everyone but its author
                queryable = queryable.VisibleTo(currentUserAccessor.GetCurrentUsername());
            }
            else
            {
                queryable = queryable.Where(x => !x.IsDraft);
            }

            var bookmarkOwnerId = 0;
            if (message.IsBookmarkList)
            {
                var username = currentUserAccessor.GetCurrentUsername();
                bookmarkOwnerId = await context
                    .Persons.Where(x => x.Username == username)
                    .Select(x => x.PersonId)
                    .FirstOrDefaultAsync(cancellationToken);
                queryable = queryable.Where(x =>
                    x.ArticleBookmarks.Any(y => y.PersonId == bookmarkOwnerId)
                );
            }

            if (message.IsFeed && currentUserAccessor.GetCurrentUsername() != null)
            {
                // note: Person.Followers holds the FollowedPeople rows where this person is the
                // observer, i.e. the people this person follows
                var currentUser = await context
                    .Persons.Include(x => x.Followers)
                    .FirstOrDefaultAsync(
                        x => x.Username == currentUserAccessor.GetCurrentUsername(),
                        cancellationToken
                    );

                if (currentUser is null)
                {
                    throw new RestException(HttpStatusCode.NotFound, "user", Constants.NOT_FOUND);
                }
                queryable = queryable.Where(x =>
                    currentUser.Followers.Select(y => y.TargetId).Contains(x.Author!.PersonId)
                );
            }

            if (!string.IsNullOrWhiteSpace(message.Tag))
            {
                var tag = await context.ArticleTags.FirstOrDefaultAsync(
                    x => x.TagId == message.Tag,
                    cancellationToken
                );
                if (tag != null)
                {
                    queryable = queryable.Where(x =>
                        x.ArticleTags.Select(y => y.TagId).Contains(tag.TagId)
                    );
                }
                else
                {
                    return new ArticlesEnvelope();
                }
            }

            if (!string.IsNullOrWhiteSpace(message.Author))
            {
                var author = await context.Persons.FirstOrDefaultAsync(
                    x => x.Username == message.Author,
                    cancellationToken
                );
                if (author != null)
                {
                    queryable = queryable.Where(x => x.Author == author);
                }
                else
                {
                    return new ArticlesEnvelope();
                }
            }

            if (!string.IsNullOrWhiteSpace(message.FavoritedUsername))
            {
                var author = await context.Persons.FirstOrDefaultAsync(
                    x => x.Username == message.FavoritedUsername,
                    cancellationToken
                );
                if (author != null)
                {
                    queryable = queryable.Where(x =>
                        x.ArticleFavorites.Any(y => y.PersonId == author.PersonId)
                    );
                }
                else
                {
                    return new ArticlesEnvelope();
                }
            }

            // bookmarks: newest bookmark first. drafts have no publication date to sort by
            var ordered = message.IsBookmarkList
                ? queryable.OrderByDescending(x =>
                    x.ArticleBookmarks.Where(y => y.PersonId == bookmarkOwnerId)
                        .Select(y => y.CreatedAt)
                        .FirstOrDefault()
                )
                : queryable
                    .OrderByDescending(x => message.IsDraftList ? x.CreatedAt : x.PublishedAt)
                    .ThenByDescending(x => x.CreatedAt);
            var articles = await ordered
                .ThenByDescending(x => x.ArticleId)
                .Skip(message.Offset ?? 0)
                .Take(message.Limit ?? 20)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            // the spec omits the article body in list responses (null values are not serialized)
            foreach (var article in articles)
            {
                article.Body = null;
            }

            await context.SetViewerStateAsync(
                articles,
                currentUserAccessor.GetCurrentUsername(),
                cancellationToken
            );

            return new ArticlesEnvelope { Articles = articles, ArticlesCount = queryable.Count() };
        }
    }
}
