using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.Infrastructure.Errors;
using Conduit.IntegrationTests.Features.Users;
using Xunit;
using CommentFeature = Conduit.Features.Comments;
using FavoriteFeature = Conduit.Features.Favorites;
using TagFeature = Conduit.Features.Tags;
using UserFeature = Conduit.Features.Users;

namespace Conduit.IntegrationTests.Features.Articles;

public class DraftTests : SliceFixture
{
    private static readonly string Author = UserHelpers.DefaultUserName;

    private async Task<Domain.Article> CreateDraft()
    {
        var article = await ArticleHelpers.CreateArticle(
            this,
            new Create.Command(
                new Create.ArticleData
                {
                    Title = "Draft",
                    Description = "Description",
                    Body = "Body",
                    TagList = ["secret"],
                    Draft = true,
                }
            )
        );
        await SendAsync(
            new UserFeature.Create.Command(
                new UserFeature.Create.UserData("reader", "reader@example.com", "password")
            )
        );
        return article;
    }

    private ValueTask<ArticlesEnvelope> List(string user, bool drafts) =>
        new List.QueryHandler(GetDbContext(), new StubCurrentUserAccessor(user)).Handle(
            new List.Query(null, null, null, null, null, IsDraftList: drafts),
            CancellationToken.None
        );

    private Task<TagFeature.TagsEnvelope> Tags() =>
        new TagFeature.List.QueryHandler(GetDbContext())
            .Handle(new TagFeature.List.Query(), CancellationToken.None)
            .AsTask();

    [Fact]
    public async Task Expect_Draft_Only_In_Own_Draft_List()
    {
        await CreateDraft();

        Assert.Empty((await List(Author, drafts: false)).Articles);
        Assert.Single((await List(Author, drafts: true)).Articles);
        Assert.Empty((await List("reader", drafts: true)).Articles);
        Assert.Empty((await Tags()).Tags);
    }

    [Fact]
    public async Task Expect_Draft_Not_Found_For_Others()
    {
        var slug = (await CreateDraft()).Slug!;
        var reader = new StubCurrentUserAccessor("reader");
        var token = CancellationToken.None;

        Task[] attempts =
        [
            new Details.QueryHandler(GetDbContext(), reader)
                .Handle(new Details.Query(slug), token)
                .AsTask(),
            new Edit.Handler(GetDbContext(), reader)
                .Handle(new Edit.Command(new(new Edit.ArticleData { Body = "x" }), slug), token)
                .AsTask(),
            new Delete.QueryHandler(GetDbContext(), reader)
                .Handle(new Delete.Command(slug), token)
                .AsTask(),
            new CommentFeature.List.QueryHandler(GetDbContext(), reader)
                .Handle(new CommentFeature.List.Query(slug), token)
                .AsTask(),
            new CommentFeature.Create.Handler(GetDbContext(), reader)
                .Handle(new CommentFeature.Create.Command(new(new("c")), slug), token)
                .AsTask(),
            new FavoriteFeature.Add.QueryHandler(GetDbContext(), reader)
                .Handle(new FavoriteFeature.Add.Command(slug), token)
                .AsTask(),
        ];

        foreach (var attempt in attempts)
        {
            var ex = await Assert.ThrowsAsync<RestException>(() => attempt);
            Assert.Equal(HttpStatusCode.NotFound, ex.Code);
        }
    }

    [Fact]
    public async Task Expect_Published_Draft_To_Be_Visible()
    {
        var slug = (await CreateDraft()).Slug!;

        var published = await new Edit.Handler(
            GetDbContext(),
            new StubCurrentUserAccessor(Author)
        ).Handle(
            new Edit.Command(new(new Edit.ArticleData { Draft = false }), slug),
            CancellationToken.None
        );

        Assert.Single((await List("reader", drafts: false)).Articles);
        Assert.Equal(["secret"], (await Tags()).Tags);
        Assert.DoesNotContain(
            "\"draft\":",
            JsonSerializer.Serialize(published.Article, JsonSerializerOptions.Web)
        );
    }
}
