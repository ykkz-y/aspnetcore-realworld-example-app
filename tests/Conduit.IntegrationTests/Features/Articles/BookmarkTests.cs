using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.IntegrationTests.Features.Users;
using Xunit;
using BookmarkFeature = Conduit.Features.Bookmarks;
using UserFeature = Conduit.Features.Users;

namespace Conduit.IntegrationTests.Features.Articles;

public class BookmarkTests : SliceFixture
{
    private static readonly StubCurrentUserAccessor Author = new(UserHelpers.DefaultUserName);
    private static readonly StubCurrentUserAccessor Reader = new("reader");

    private async Task CreateUsers()
    {
        await UserHelpers.CreateDefaultUser(this);
        await SendAsync(
            new UserFeature.Create.Command(
                new UserFeature.Create.UserData("reader", "reader@example.com", "password")
            )
        );
    }

    private async Task<string> CreateArticle(string title) => (
            await new Create.Handler(GetDbContext(), Author).Handle(
                new Create.Command(
                    new Create.ArticleData
                    {
                        Title = title,
                        Description = "Description",
                        Body = "Body",
                    }
                ),
                CancellationToken.None
            )
        ).Article.Slug!;

    private async Task<Domain.Article> Bookmark(string slug, bool bookmarked) =>
        (
            await new BookmarkFeature.Set.Handler(GetDbContext(), Reader).Handle(
                new BookmarkFeature.Set.Command(slug, bookmarked),
                CancellationToken.None
            )
        ).Article;

    private async Task<string[]> Bookmarks(StubCurrentUserAccessor user) =>
        [
            .. (
                await new List.QueryHandler(GetDbContext(), user).Handle(
                    new List.Query(null, null, null, null, null, IsBookmarkList: true),
                    CancellationToken.None
                )
            ).Articles.Select(x => x.Slug!),
        ];

    [Fact]
    public async Task Expect_Own_Bookmarks_Newest_First()
    {
        await CreateUsers();
        var first = await CreateArticle("first");
        var second = await CreateArticle("second");

        await Bookmark(second, true);
        await Bookmark(first, true);
        await Bookmark(first, true);

        Assert.Equal([first, second], await Bookmarks(Reader));
        Assert.Empty(await Bookmarks(Author));
    }

    [Fact]
    public async Task Expect_Bookmarked_Only_When_True()
    {
        await CreateUsers();
        var slug = await CreateArticle("one");

        var added = JsonSerializer.Serialize(await Bookmark(slug, true), JsonSerializerOptions.Web);
        var removed = JsonSerializer.Serialize(
            await Bookmark(slug, false),
            JsonSerializerOptions.Web
        );

        Assert.Contains("\"bookmarked\":true", added);
        Assert.DoesNotContain("\"bookmarked\":", removed);
        Assert.Empty(await Bookmarks(Reader));
    }

    [Fact]
    public async Task Expect_Draft_To_Be_Hidden_From_Bookmarks()
    {
        await CreateUsers();
        var slug = await CreateArticle("back to draft");
        await Bookmark(slug, true);

        await new Edit.Handler(GetDbContext(), Author).Handle(
            new Edit.Command(new(new Edit.ArticleData { Draft = true }), slug),
            CancellationToken.None
        );

        Assert.Empty(await Bookmarks(Reader));
    }
}
