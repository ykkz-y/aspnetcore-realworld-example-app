using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Domain;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Articles;

public class Create
{
    public class ArticleData
    {
        public string? Title { get; init; }

        public string? Description { get; init; }

        public string? Body { get; init; }

        public string[]? TagList { get; init; }

        public bool Draft { get; init; }
    }

    public class ArticleDataValidator : AbstractValidator<ArticleData>
    {
        public ArticleDataValidator()
        {
            RuleFor(x => x.Title).NotEmpty().WithMessage(Constants.BLANK);
            RuleFor(x => x.Description).NotEmpty().WithMessage(Constants.BLANK);
            RuleFor(x => x.Body).NotEmpty().WithMessage(Constants.BLANK);
            // checked as a whole so that the error is reported as tagList, not tagList[0]
            RuleFor(x => x.TagList)
                .Must(x => !x.Contains(null))
                .When(x => x.TagList is not null)
                .WithMessage(Constants.INVALID);
        }
    }

    public record Command(ArticleData Article) : IRequest<ArticleEnvelope>;

    public class CommandValidator : AbstractValidator<Command>
    {
        public CommandValidator() =>
            RuleFor(x => x.Article).NotNull().SetValidator(new ArticleDataValidator());
    }

    public class Handler(ConduitContext context, ICurrentUserAccessor currentUserAccessor)
        : IRequestHandler<Command, ArticleEnvelope>
    {
        public async ValueTask<ArticleEnvelope> Handle(
            Command message,
            CancellationToken cancellationToken
        )
        {
            var author = await context.Persons.FirstAsync(
                x => x.Username == currentUserAccessor.GetCurrentUsername(),
                cancellationToken
            );
            var tags = await context.Tags.GetOrAddAsync(
                message.Article.TagList ?? [],
                cancellationToken
            );

            // duplicate titles are allowed: each article gets a unique slug
            var uniqueSlug = await context.Articles.UniqueSlugAsync(
                message.Article.Title,
                null,
                cancellationToken
            );

            var now = DateTime.UtcNow;
            var article = new Article
            {
                Author = author,
                Body = message.Article.Body,
                CreatedAt = now,
                UpdatedAt = now,
                PublishedAt = message.Article.Draft ? null : now,
                Description = message.Article.Description,
                Title = message.Article.Title,
                Slug = uniqueSlug,
                IsDraft = message.Article.Draft,
            };
            await context.Articles.AddAsync(article, cancellationToken);

            await context.ArticleTags.AddRangeAsync(
                tags.Select(x => new ArticleTag { Article = article, Tag = x }),
                cancellationToken
            );

            await context.SaveChangesAsync(cancellationToken);

            await context.SetViewerStateAsync(
                [article],
                currentUserAccessor.GetCurrentUsername(),
                cancellationToken
            );

            return new ArticleEnvelope(article);
        }
    }
}
