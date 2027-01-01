using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.IntegrationTests.Features.Users;
using Xunit;

namespace Conduit.IntegrationTests.Features.Articles;

public class ReservedSlugTests : SliceFixture
{
    private static Create.Command NewArticle(string title) =>
        new(
            new Create.ArticleData
            {
                Title = title,
                Description = "Description",
                Body = "Body",
            }
        );

    [Fact]
    public async Task Expect_Create_To_Avoid_Reserved_Slug()
    {
        var article = await ArticleHelpers.CreateArticle(this, NewArticle("Feed"));

        Assert.Equal("feed-1", article.Slug);
    }

    [Fact]
    public async Task Expect_Edit_To_Avoid_Reserved_Slug()
    {
        var article = await ArticleHelpers.CreateArticle(this, NewArticle("Other"));

        var edited = await new Edit.Handler(
            GetDbContext(),
            new StubCurrentUserAccessor(UserHelpers.DefaultUserName)
        ).Handle(
            new Edit.Command(new(new Edit.ArticleData { Title = "feed!" }), article.Slug!),
            CancellationToken.None
        );

        Assert.Equal("feed-1", edited.Article.Slug);
    }
}
