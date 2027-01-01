using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Conduit.Infrastructure.Errors;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Articles = Conduit.Features.Articles;
using Bookmarks = Conduit.Features.Bookmarks;
using Favorites = Conduit.Features.Favorites;
using Followers = Conduit.Features.Followers;
using Users = Conduit.Features.Users;

namespace Conduit.IntegrationTests;

public class ConcurrencyTests : SqliteFixture
{
    private static Users.Create.Command NewUser(string username, string email) =>
        new(new Users.Create.UserData(username, email, "password"));

    private static Articles.Create.Command NewArticle(string title, params string[] tags) =>
        new(
            new Articles.Create.ArticleData
            {
                Title = title,
                Description = "Description",
                Body = "Body",
                TagList = tags,
            }
        );

    private async Task CreateCurrentUser() =>
        await SendAsync(NewUser(CurrentUser, "user@example.com"));

    [Theory]
    [InlineData("same", "other@example.com", "username")]
    [InlineData("other", "same@example.com", "email")]
    public async Task Expect_Registration_Race_To_Conflict(
        string rivalName,
        string rivalEmail,
        string field
    )
    {
        var ex = await Assert.ThrowsAsync<RestException>(() =>
            SendWithRivalAsync(NewUser("same", "same@example.com"), NewUser(rivalName, rivalEmail))
        );

        Assert.Equal(HttpStatusCode.Conflict, ex.Code);
        Assert.Equivalent(new RestException(ex.Code, field, Constants.IN_USE).Errors, ex.Errors);
        Assert.Equal(1, await QueryAsync(db => db.Persons.CountAsync()));
    }

    [Fact]
    public async Task Expect_User_Edit_Race_To_Conflict()
    {
        await CreateCurrentUser();

        var ex = await Assert.ThrowsAsync<RestException>(() =>
            SendWithRivalAsync(
                new Users.Edit.Command(new Users.Edit.UserData { Email = "same@example.com" }),
                NewUser("rival", "same@example.com")
            )
        );

        Assert.Equal(HttpStatusCode.Conflict, ex.Code);
        Assert.Equal(
            "user@example.com",
            await QueryAsync(db =>
                db.Persons.Where(x => x.Username == CurrentUser).Select(x => x.Email).SingleAsync()
            )
        );
    }

    [Fact]
    public async Task Expect_Article_Race_To_Get_Next_Slug()
    {
        await CreateCurrentUser();

        var created = await SendWithRivalAsync(NewArticle("same"), NewArticle("same"));

        Assert.Equal("same-1", created.Article.Slug);
        Assert.Equal(2, await QueryAsync(db => db.Articles.CountAsync()));
    }

    [Fact]
    public async Task Expect_Article_Edit_Race_To_Get_Next_Slug()
    {
        await CreateCurrentUser();
        await SendAsync(NewArticle("before"));

        var edited = await SendWithRivalAsync(
            new Articles.Edit.Command(
                new(new Articles.Edit.ArticleData { Title = "same" }),
                "before"
            ),
            NewArticle("same")
        );

        Assert.Equal("same-1", edited.Article.Slug);
    }

    [Fact]
    public async Task Expect_New_Tag_Race_To_Share_The_Tag()
    {
        await CreateCurrentUser();

        var created = await SendWithRivalAsync(NewArticle("one", "tag"), NewArticle("two", "tag"));

        Assert.Equal(["tag"], created.Article.TagList);
        Assert.Equal(1, await QueryAsync(db => db.Tags.CountAsync()));
        Assert.Equal(2, await QueryAsync(db => db.Articles.CountAsync()));
    }

    [Fact]
    public async Task Expect_Favorite_Race_To_Succeed()
    {
        await CreateCurrentUser();
        await SendAsync(NewArticle("one"));
        var add = new Favorites.Add.Command("one");
        var delete = new Favorites.Delete.Command("one");

        var added = await SendWithRivalAsync(add, add);
        var deleted = await SendWithRivalAsync(delete, delete);

        Assert.True(added.Article.Favorited);
        Assert.Equal(1, added.Article.FavoritesCount);
        Assert.False(deleted.Article.Favorited);
        Assert.Equal(0, deleted.Article.FavoritesCount);
    }

    [Fact]
    public async Task Expect_Bookmark_Race_To_Succeed()
    {
        await CreateCurrentUser();
        await SendAsync(NewArticle("one"));
        var add = new Bookmarks.Set.Command("one", true);
        var delete = new Bookmarks.Set.Command("one", false);

        var added = await SendWithRivalAsync(add, add);
        var deleted = await SendWithRivalAsync(delete, delete);

        Assert.True(added.Article.Bookmarked);
        Assert.False(deleted.Article.Bookmarked);
    }

    [Fact]
    public async Task Expect_Follow_Race_To_Succeed()
    {
        await CreateCurrentUser();
        await SendAsync(NewUser("target", "target@example.com"));
        var add = new Followers.Add.Command("target");
        var delete = new Followers.Delete.Command("target");

        var added = await SendWithRivalAsync(add, add);
        var deleted = await SendWithRivalAsync(delete, delete);

        Assert.True(added.Profile.IsFollowed);
        Assert.False(deleted.Profile.IsFollowed);
    }
}
