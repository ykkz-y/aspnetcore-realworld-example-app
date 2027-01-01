using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Domain;
using Conduit.Features.Articles;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Bookmarks;

// adds or removes the current user's bookmark; repeating the same operation is not an error
public class Set
{
    public record Command(string Slug, bool Bookmarked) : IRequest<ArticleEnvelope>;

    public class CommandValidator : AbstractValidator<Command>
    {
        public CommandValidator() => RuleFor(x => x.Slug).NotNull().NotEmpty();
    }

    public class Handler(ConduitContext context, ICurrentUserAccessor currentUserAccessor)
        : IRequestHandler<Command, ArticleEnvelope>
    {
        public async ValueTask<ArticleEnvelope> Handle(
            Command message,
            CancellationToken cancellationToken
        )
        {
            var username = currentUserAccessor.GetCurrentUsername();
            var article =
                await context
                    .Articles.GetAllData()
                    .VisibleTo(username)
                    .FirstOrDefaultAsync(x => x.Slug == message.Slug, cancellationToken)
                ?? throw new RestException(HttpStatusCode.NotFound, "article", Constants.NOT_FOUND);
            var person =
                await context.Persons.FirstOrDefaultAsync(
                    x => x.Username == username,
                    cancellationToken
                ) ?? throw new RestException(HttpStatusCode.NotFound, "user", Constants.NOT_FOUND);

            var bookmark = await context.ArticleBookmarks.FirstOrDefaultAsync(
                x => x.ArticleId == article.ArticleId && x.PersonId == person.PersonId,
                cancellationToken
            );

            if (message.Bookmarked && bookmark is null)
            {
                await context.ArticleBookmarks.AddAsync(
                    new ArticleBookmark
                    {
                        ArticleId = article.ArticleId,
                        PersonId = person.PersonId,
                        CreatedAt = DateTime.UtcNow,
                    },
                    cancellationToken
                );
            }
            else if (!message.Bookmarked && bookmark is not null)
            {
                context.ArticleBookmarks.Remove(bookmark);
            }

            await context.SaveChangesAsync(cancellationToken);
            await context.SetViewerStateAsync([article], username, cancellationToken);

            return new ArticleEnvelope(article);
        }
    }
}
