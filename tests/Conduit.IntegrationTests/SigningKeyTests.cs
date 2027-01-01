using System;
using System.Collections.Generic;
using Conduit.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Conduit.IntegrationTests;

public class SigningKeyTests
{
    private static byte[] Resolve(string? configured)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Conduit_JwtSigningKey"] = configured }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddJwt(configuration);
        using var provider = services.BuildServiceProvider();
        var credentials = provider
            .GetRequiredService<IOptions<JwtIssuerOptions>>()
            .Value.SigningCredentials!;

        return ((SymmetricSecurityKey)credentials.Key).Key;
    }

    [Fact]
    public void Expect_Configured_Key() =>
        Assert.Equal(
            "0123456789abcdef0123456789abcdef"u8.ToArray(),
            Resolve("0123456789abcdef0123456789abcdef")
        );

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Expect_Random_Key_When_Not_Configured(string? configured)
    {
        var first = Resolve(configured);

        Assert.Equal(32, first.Length);
        Assert.NotEqual(first, Resolve(configured));
    }

    [Fact]
    public void Expect_Short_Key_To_Fail() =>
        Assert.Throws<InvalidOperationException>(() => Resolve("too-short"));
}
