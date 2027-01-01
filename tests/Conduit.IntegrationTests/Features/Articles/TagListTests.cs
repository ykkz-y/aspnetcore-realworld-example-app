using System.Linq;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.Infrastructure.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;
using UserFeature = Conduit.Features.Users;

namespace Conduit.IntegrationTests.Features.Articles;

// uses SQLite because InMemory does not check foreign keys
public class TagListTests : SqliteFixture
{
    private async Task<string[]> Create(params string[] tags)
    {
        await SendAsync(
            new UserFeature.Create.Command(
                new UserFeature.Create.UserData(CurrentUser, "user@example.com", "password")
            )
        );
        var created = await SendAsync(
            new Create.Command(
                new Create.ArticleData
                {
                    Title = "one",
                    Description = "Description",
                    Body = "Body",
                    TagList = tags,
                }
            )
        );
        return [.. created.Article.TagList];
    }

    private async Task<string[]> Edit(params string[] tags)
    {
        var edited = await SendAsync(
            new Edit.Command(new(new Edit.ArticleData { TagList = tags }), "one")
        );
        return [.. edited.Article.TagList.Order()];
    }

    private Task<string[]> StoredTags() =>
        QueryAsync(db => db.Tags.Select(x => x.TagId!).OrderBy(x => x).ToArrayAsync());

    [Fact]
    public async Task Expect_Create_To_Ignore_Repeated_Tags()
    {
        Assert.Equal(["b", "a"], await Create("b", "a", "b"));
        Assert.Equal(["a", "b"], await StoredTags());
    }

    [Fact]
    public async Task Expect_Edit_To_Add_Unknown_Tags()
    {
        await Create("old", "kept");

        Assert.Equal(["kept", "new"], await Edit("kept", "new"));
        Assert.Equal(["kept", "new", "old"], await StoredTags());
    }

    [Fact]
    public async Task Expect_Edit_To_Ignore_Repeated_Tags()
    {
        await Create("kept");

        Assert.Equal(["kept", "new"], await Edit("new", "kept", "new", "kept"));
    }

    [Fact]
    public async Task Expect_Create_To_Reject_Null_Tag()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() => Create("a", null!));

        AssertInvalidTagList(ex);
    }

    [Fact]
    public async Task Expect_Edit_To_Reject_Null_Tag()
    {
        await Create("kept");

        var ex = await Assert.ThrowsAsync<ValidationException>(() => Edit("new", null!));

        AssertInvalidTagList(ex);
        Assert.Equal(["kept"], await StoredTags());
    }

    private static void AssertInvalidTagList(ValidationException exception)
    {
        var error = Assert.Single(exception.Errors);
        Assert.EndsWith(".TagList", error.PropertyName);
        Assert.Equal(Constants.INVALID, error.ErrorMessage);
    }
}
