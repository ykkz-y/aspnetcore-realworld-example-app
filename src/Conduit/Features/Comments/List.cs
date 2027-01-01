using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Comments;

public class List
{
    public record Query(string Slug) : IRequest<CommentsEnvelope>;

    public class QueryHandler(ConduitContext context, ICurrentUserAccessor currentUserAccessor)
        : IRequestHandler<Query, CommentsEnvelope>
    {
        public async ValueTask<CommentsEnvelope> Handle(
            Query message,
            CancellationToken cancellationToken
        )
        {
            var article = await context
                .Articles.Include(x => x.Comments)
                    .ThenInclude(x => x.Author)
                .VisibleTo(currentUserAccessor.GetCurrentUsername())
                .FirstOrDefaultAsync(x => x.Slug == message.Slug, cancellationToken);

            if (article == null)
            {
                throw new RestException(HttpStatusCode.NotFound, "article", Constants.NOT_FOUND);
            }

            await context.SetFollowingAsync(
                article.Comments.Select(x => x.Author),
                currentUserAccessor.GetCurrentUsername(),
                cancellationToken
            );

            return new CommentsEnvelope(article.Comments);
        }
    }
}
