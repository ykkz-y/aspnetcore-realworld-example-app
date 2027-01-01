using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Conduit.Features.Articles;
using Conduit.IntegrationTests.Features.Users;
using Xunit;

namespace Conduit.IntegrationTests.Features.Articles;

public class PublishedAtTests : SliceFixture
{
    private static readonly StubCurrentUserAccessor Author = new(UserHelpers.DefaultUserName);

    private async Task<Domain.Article> Create(string title, bool draft) =>
        (
            await new Create.Handler(GetDbContext(), Author).Handle(
                new Create.Command(
                    new Create.ArticleData
                    {
                        Title = title,
                        Description = "Description",
                        Body = "Body",
                        Draft = draft,
                    }
                ),
                CancellationToken.None
            )
        ).Article;

    private async Task<Domain.Article> SetDraft(string slug, bool draft) =>
        (
            await new Edit.Handler(GetDbContext(), Author).Handle(
                new Edit.Command(new(new Edit.ArticleData { Draft = draft }), slug),
                CancellationToken.None
            )
        ).Article;

    private static bool HasPublishedAt(Domain.Article article) =>
        JsonSerializer.Serialize(article, JsonSerializerOptions.Web).Contains("\"publishedAt\":");

    [Fact]
    public async Task Expect_List_In_Publication_Order()
    {
        await UserHelpers.CreateDefaultUser(this);
        var written = await Create("written first", draft: true);
        var direct = await Create("published directly", draft: false);
        var published = await SetDraft(written.Slug!, draft: false);

        var list = await new List.QueryHandler(GetDbContext(), Author).Handle(
            new List.Query(null, null, null, null, null),
            CancellationToken.None
        );

        Assert.Equal(["written-first", "published-directly"], list.Articles.Select(x => x.Slug!));
        Assert.True(HasPublishedAt(published));
        Assert.False(HasPublishedAt(direct));
    }

    [Fact]
    public async Task Expect_First_Publication_Date_To_Be_Kept()
    {
        await UserHelpers.CreateDefaultUser(this);
        var slug = (await Create("again", draft: true)).Slug!;
        var first = (await SetDraft(slug, draft: false)).PublishedAt;

        await SetDraft(slug, draft: true);
        var again = await SetDraft(slug, draft: false);

        Assert.NotNull(first);
        Assert.Equal(first, again.PublishedAt);
    }
}
