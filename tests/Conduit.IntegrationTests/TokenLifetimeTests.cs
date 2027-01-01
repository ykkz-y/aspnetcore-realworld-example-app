using System;
using System.IdentityModel.Tokens.Jwt;
using Conduit.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Conduit.IntegrationTests;

public class TokenLifetimeTests
{
    [Fact]
    public void Expect_Token_To_Be_Valid_For_One_Day()
    {
        var services = new ServiceCollection();
        services.AddJwt(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var generator = new JwtTokenGenerator(
            provider.GetRequiredService<IOptions<JwtIssuerOptions>>()
        );

        var token = new JwtSecurityTokenHandler().ReadJwtToken(generator.CreateToken("user"));

        // exp and nbf are stored in whole seconds
        Assert.InRange(
            token.ValidTo - token.ValidFrom,
            TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1),
            TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1)
        );
    }
}
