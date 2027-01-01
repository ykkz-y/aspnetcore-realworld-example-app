using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Xunit;
using Favorites = Conduit.Features.Favorites;

namespace Conduit.IntegrationTests.Features.Articles;

public class FavoritedTests : SliceFixture
{
    [Theory]
    [InlineData("reader", true)]
    [InlineData("username", false)]
    [InlineData(null, false)]
    public async Task Expect_Favorited_Only_For_The_User_Who_Favorited(
        string? viewer,
        bool expected
    )
    {
        var article = await ArticleHelpers.CreateArticle(
            this,
            new Create.Command(
                new Create.ArticleData
                {
                    Title = "Favorited article",
                    Description = "Description",
                    Body = "Body",
                }
            )
        );
        await SendAsync(
            new Conduit.Features.Users.Create.Command(
                new Conduit.Features.Users.Create.UserData(
                    "reader",
                    "reader@example.com",
                    "password"
                )
            )
        );
        await new Favorites.Add.QueryHandler(
            GetDbContext(),
            new StubCurrentUserAccessor("reader")
        ).Handle(new Favorites.Add.Command(article.Slug!), CancellationToken.None);
        var accessor = new StubCurrentUserAccessor(viewer!);

        var details = await new Details.QueryHandler(GetDbContext(), accessor).Handle(
            new Details.Query(article.Slug!),
            CancellationToken.None
        );
        var list = await new List.QueryHandler(GetDbContext(), accessor).Handle(
            new List.Query(null, null, null, null, null),
            CancellationToken.None
        );

        Assert.Equal(expected, details.Article.Favorited);
        Assert.Equal(expected, list.Articles.Single().Favorited);
        Assert.Equal(1, details.Article.FavoritesCount);
    }
}
