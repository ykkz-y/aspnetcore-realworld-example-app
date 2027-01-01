using Conduit.Infrastructure;
using Xunit;

namespace Conduit.IntegrationTests.Features.Articles;

public class SlugTests
{
    [Theory]
    [InlineData("Hello,  World!", "hello-world")]
    [InlineData("日本語の題名", "日本語の題名")]
    [InlineData("ASP.NET の　勉強", "aspnet-の-勉強")]
    [InlineData("𠮷野家", "𠮷野家")]
    [InlineData("!!!", "article")]
    public void Expect_Slug(string title, string expected) =>
        Assert.Equal(expected, title.GenerateSlug());

    [Fact]
    public void Expect_Slug_Not_To_Split_Surrogate_Pair() =>
        Assert.Equal(new string('a', 44), (new string('a', 44) + "𠮷").GenerateSlug());
}
