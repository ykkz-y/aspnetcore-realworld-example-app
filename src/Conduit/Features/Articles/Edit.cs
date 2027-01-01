using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Domain;
using Conduit.Infrastructure;
using Conduit.Infrastructure.Errors;
using FluentValidation;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Features.Articles;

public class Edit
{
    // the setter records whether tagList was present in the request body: the RealWorld spec
    // preserves tags when the field is absent, clears them on [], and rejects an explicit null
    public class ArticleData
    {
        private string[]? _tagList;

        public string? Title { get; set; }

        public string? Description { get; set; }

        public string? Body { get; set; }

        public bool? Draft { get; set; }

        public string[]? TagList
        {
            get => _tagList;
            set
            {
                _tagList = value;
                TagListSet = true;
            }
        }

        [JsonIgnore]
        public bool TagListSet { get; private set; }
    }

    public record Command(Model Model, string Slug) : IRequest<ArticleEnvelope>;

    public record Model(ArticleData Article);

    public class CommandValidator : AbstractValidator<Command>
    {
        public CommandValidator()
        {
            RuleFor(x => x.Model.Article).NotNull();
            RuleFor(x => x.Model.Article.TagList)
                .NotNull()
                .When(x => x.Model.Article is { TagListSet: true });
            // checked as a whole so that the error is reported as tagList, not tagList[0]
            RuleFor(x => x.Model.Article.TagList)
                .Must(x => !x.Contains(null))
                .When(x => x.Model.Article is { TagList: not null })
                .WithMessage(Constants.INVALID);
        }
    }

    public class Handler(ConduitContext context, ICurrentUserAccessor currentUserAccessor)
        : IRequestHandler<Command, ArticleEnvelope>
    {
        public async ValueTask<ArticleEnvelope> Handle(
            Command message,
            CancellationToken cancellationToken
        )
        {
            var article = await context
                .Articles.Include(x => x.ArticleTags) // include also the article tags since they also need to be updated
                .Include(x => x.Author)
                .VisibleTo(currentUserAccessor.GetCurrentUsername())
                .Where(x => x.Slug == message.Slug)
                .FirstOrDefaultAsync(cancellationToken);

            if (article == null)
            {
                throw new RestException(HttpStatusCode.NotFound, "article", Constants.NOT_FOUND);
            }

            if (article.Author?.Username != currentUserAccessor.GetCurrentUsername())
            {
                throw new RestException(HttpStatusCode.Forbidden, "article", Constants.FORBIDDEN);
            }

            article.Description = message.Model.Article.Description ?? article.Description;
            article.Body = message.Model.Article.Body ?? article.Body;
            article.IsDraft = message.Model.Article.Draft ?? article.IsDraft;
            if (!article.IsDraft)
            {
                // kept when an article goes back to draft and is published again
                article.PublishedAt ??= DateTime.UtcNow;
            }
            if (
                !string.IsNullOrEmpty(message.Model.Article.Title)
                && message.Model.Article.Title != article.Title
            )
            {
                article.Title = message.Model.Article.Title;
                article.Slug = await context.Articles.UniqueSlugAsync(
                    article.Title,
                    article.ArticleId,
                    cancellationToken
                );
            }

            // when tagList is absent from the request the current tags are preserved
            var articleTagList = message.Model.Article.TagListSet
                ? (message.Model.Article.TagList ?? [])
                : article.ArticleTags.Where(x => x.TagId is not null).Select(x => x.TagId!);

            var tagsToAdd = await context.Tags.GetOrAddAsync(
                articleTagList.Where(tag => article.ArticleTags.All(x => x.TagId != tag)),
                cancellationToken
            );
            var articleTagsToCreate = tagsToAdd
                .Select(tag => new ArticleTag { Article = article, Tag = tag })
                .ToList();
            var articleTagsToDelete = GetArticleTagsToDelete(article, articleTagList);

            if (
                context.ChangeTracker.Entries().First(x => x.Entity == article).State
                    == EntityState.Modified
                || articleTagsToCreate.Count != 0
                || articleTagsToDelete.Count != 0
            )
            {
                article.UpdatedAt = DateTime.UtcNow;
            }

            // add the new article tags
            await context.ArticleTags.AddRangeAsync(articleTagsToCreate, cancellationToken);

            // delete the tags that do not exist anymore
            context.ArticleTags.RemoveRange(articleTagsToDelete);

            await context.SaveChangesAsync(cancellationToken);

            article = await context
                .Articles.GetAllData()
                .Where(x => x.Slug == article.Slug)
                .FirstOrDefaultAsync(x => x.ArticleId == article.ArticleId, cancellationToken);
            if (article is null)
            {
                throw new RestException(HttpStatusCode.NotFound, "article", Constants.NOT_FOUND);
            }

            await context.SetViewerStateAsync(
                [article],
                currentUserAccessor.GetCurrentUsername(),
                cancellationToken
            );

            return new ArticleEnvelope(article);
        }

        /// <summary>
        /// check which article tags need to be deleted
        /// </summary>
        private static List<ArticleTag> GetArticleTagsToDelete(
            Article article,
            IEnumerable<string> articleTagList
        )
        {
            var articleTagsToDelete = new List<ArticleTag>();
            foreach (var tag in article.ArticleTags)
            {
                var at = articleTagList.FirstOrDefault(t => t == tag.TagId);
                if (at == null)
                {
                    articleTagsToDelete.Add(tag);
                }
            }

            return articleTagsToDelete;
        }
    }
}
