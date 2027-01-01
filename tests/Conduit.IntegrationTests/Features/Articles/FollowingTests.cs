using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.IntegrationTests.Features.Users;
using Xunit;
using CommentsFeature = Conduit.Features.Comments;
using Followers = Conduit.Features.Followers;
using Profiles = Conduit.Features.Profiles;
using UsersFeature = Conduit.Features.Users;

namespace Conduit.IntegrationTests.Features.Articles;

public class FollowingTests : SliceFixture
{
    [Theory]
    [InlineData("reader", true)]
    [InlineData("username", false)]
    [InlineData(null, false)]
    public async Task Expect_Following_Only_For_A_Follower(string? viewer, bool expected)
    {
        var article = await ArticleHelpers.CreateArticle(
            this,
            new Create.Command(
                new Create.ArticleData
                {
                    Title = "Followed author",
                    Description = "Description",
                    Body = "Body",
                }
            )
        );
        await SendAsync(
            new UsersFeature.Create.Command(
                new UsersFeature.Create.UserData("reader", "reader@example.com", "password")
            )
        );
        await new CommentsFeature.Create.Handler(
            GetDbContext(),
            new StubCurrentUserAccessor(UserHelpers.DefaultUserName)
        ).Handle(
            new CommentsFeature.Create.Command(new(new("comment")), article.Slug!),
            CancellationToken.None
        );
        var reader = new StubCurrentUserAccessor("reader");
        await new Followers.Add.QueryHandler(
            GetDbContext(),
            reader,
            new Profiles.ProfileReader(GetDbContext(), reader, new Conduit.Features.ConduitMapper())
        ).Handle(new Followers.Add.Command(UserHelpers.DefaultUserName), CancellationToken.None);
        var accessor = new StubCurrentUserAccessor(viewer!);

        var details = await new Details.QueryHandler(GetDbContext(), accessor).Handle(
            new Details.Query(article.Slug!),
            CancellationToken.None
        );
        var comments = await new CommentsFeature.List.QueryHandler(GetDbContext(), accessor).Handle(
            new CommentsFeature.List.Query(article.Slug!),
            CancellationToken.None
        );

        Assert.Equal(expected, details.Article.Author!.IsFollowedByCurrentUser);
        Assert.Equal(expected, comments.Comments.Single().Author!.IsFollowedByCurrentUser);
    }
}
