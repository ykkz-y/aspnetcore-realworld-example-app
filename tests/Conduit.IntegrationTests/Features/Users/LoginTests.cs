using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Conduit.Domain;
using Conduit.Features.Users;
using Conduit.Infrastructure.Errors;
using Conduit.Infrastructure.Security;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Conduit.IntegrationTests.Features.Users;

public class LoginTests : SliceFixture
{
    [Fact]
    public async Task Expect_Login_With_Malformed_Email_Fails()
    {
        var command = new Login.Command(
            new Login.UserData { Email = "user@", Password = "password" }
        );

        var ex = await Assert.ThrowsAsync<ValidationException>(() => SendAsync(command).AsTask());

        Assert.Equal(Constants.INVALID, Assert.Single(ex.Errors).ErrorMessage);
    }

    [Fact]
    public async Task Expect_Legacy_Hash_To_Be_Upgraded_On_Login()
    {
        var salt = Guid.NewGuid().ToByteArray();
        var legacyHash = HMACSHA512.HashData("realworld"u8, [.. "password"u8, .. salt]);
        await InsertAsync(
            new Person
            {
                Username = "old",
                Email = "old@example.com",
                Hash = legacyHash,
                Salt = salt,
            }
        );
        var wrong = new Login.Command(
            new Login.UserData { Email = "old@example.com", Password = "wrong-password" }
        );
        var right = new Login.Command(
            new Login.UserData { Email = "old@example.com", Password = "password" }
        );

        await Assert.ThrowsAsync<RestException>(() => SendAsync(wrong).AsTask());
        await SendAsync(right);

        var upgraded = await ExecuteDbContextAsync(db =>
            db.Persons.AsNoTracking().SingleAsync(x => x.Username == "old")
        );
        Assert.False(new PasswordHasher().NeedsRehash(upgraded.Hash));
        await SendAsync(right);
    }

    [Fact]
    public async Task Expect_Login()
    {
        var salt = Guid.NewGuid().ToByteArray();
        var person = new Person
        {
            Username = "username",
            Email = "user@example.com",
            Hash = await new PasswordHasher().Hash("password", salt),
            Salt = salt,
        };
        await InsertAsync(person);

        var command = new Login.Command(
            new Login.UserData { Email = "user@example.com", Password = "password" }
        );

        var user = await SendAsync(command);

        Assert.NotNull(user?.User);
        Assert.Equal(user.User.Email, command.User.Email);
        Assert.Equal("username", user.User.Username);
        Assert.NotNull(user.User.Token);
    }
}
