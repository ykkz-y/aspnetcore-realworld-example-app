using System.Text.Json;
using Conduit.Domain;
using Xunit;

namespace Conduit.IntegrationTests.Features.Articles;

public class SerializationTests
{
    [Fact]
    public void Expect_Article_Json_Without_Comments()
    {
        var json = JsonSerializer.Serialize(new Article(), JsonSerializerOptions.Web);

        Assert.DoesNotContain("\"comments\"", json);
        Assert.Contains("\"tagList\"", json);
    }
}
