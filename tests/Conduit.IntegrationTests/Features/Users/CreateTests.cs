using System.Linq;
using System.Threading.Tasks;
using Conduit.Features.Users;
using Conduit.Infrastructure.Errors;
using Conduit.Infrastructure.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Conduit.IntegrationTests.Features.Users;

public class CreateTests : SliceFixture
{
    [Theory]
    [InlineData("", Constants.BLANK)]
    [InlineData("not_an_email", Constants.INVALID)]
    public async Task Expect_Create_User_With_Bad_Email_Fails(string email, string message)
    {
        var command = new Create.Command(new Create.UserData("username", email, "password"));

        var ex = await Assert.ThrowsAsync<ValidationException>(() => SendAsync(command).AsTask());

        Assert.Equal(message, Assert.Single(ex.Errors).ErrorMessage);
    }

    [Fact]
    public async Task Expect_Create_User()
    {
        var command = new Create.Command(
            new Create.UserData("username", "user@example.com", "password")
        );

        await SendAsync(command);

        var created = await ExecuteDbContextAsync(db =>
            db.Persons.Where(d => d.Email == command.User.Email).SingleOrDefaultAsync()
        );

        Assert.NotNull(created);
        Assert.Equal(created.Hash, await new PasswordHasher().Hash("password", created.Salt));
    }
}
