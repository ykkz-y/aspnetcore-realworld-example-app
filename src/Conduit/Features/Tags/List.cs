using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Infrastructure;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Tags;

public class List
{
    public record Query : IRequest<TagsEnvelope>;

    public class QueryHandler(ConduitContext context) : IRequestHandler<Query, TagsEnvelope>
    {
        public async ValueTask<TagsEnvelope> Handle(
            Query message,
            CancellationToken cancellationToken
        )
        {
            var tags = await context
                // hide tags that only drafts use
                .Tags.Where(x =>
                    !x.ArticleTags.Any() || x.ArticleTags.Any(y => !y.Article!.IsDraft)
                )
                .OrderBy(x => x.TagId)
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            return new TagsEnvelope
            {
                Tags = tags?.Select(x => x.TagId ?? string.Empty).ToList() ?? new List<string>(),
            };
        }
    }
}
