using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Entities;
using Dawab.Domain.Enums;
using Dawab.Infrastructure.Data;
using Dawab.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dawab.Tests;

public class AuthServiceAuthenticationTests
{
    [Fact]
    public async Task RegisterAsync_CreatesPendingBreederWithNormalizedEmailAndProfile()
    {
        await using var context = CreateContext();
        var service = new AuthService(context);

        var response = await service.RegisterAsync(new RegisterDto
        {
            Name = "Test breeder",
            Phone = "01012345678",
            Email = " BREEDER@EXAMPLE.COM ",
            Password = "StrongPass1!",
            Role = UserRole.Breeder,
            FarmName = "Test farm",
            Governorate = "الشرقية"
        });

        var user = await context.Users.Include(item => item.BreederProfile).SingleAsync();
        Assert.Equal(UserRole.Breeder, response.Role);
        Assert.Equal(UserStatus.Pending, response.Status);
        Assert.Equal("breeder@example.com", user.Email);
        Assert.True(BCrypt.Net.BCrypt.Verify("StrongPass1!", user.PasswordHash));
        Assert.Equal("Test farm", user.BreederProfile!.FarmName);
        Assert.Equal(10, user.BreederProfile.SpaceLimit);
        Assert.Equal(user.Id.ToString(), response.Token);
    }

    [Fact]
    public async Task RegisterAsync_WhenPhoneIsAlreadyRegistered_RejectsWithoutAddingAnotherUser()
    {
        await using var context = CreateContext();
        context.Users.Add(CreateUser("01012345678", "saved-hash"));
        await context.SaveChangesAsync();
        var service = new AuthService(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegisterAsync(new RegisterDto
        {
            Name = "New user",
            Phone = "01012345678",
            Password = "StrongPass1!"
        }));

        Assert.Equal("رقم الهاتف مسجل بالفعل في النظام.", exception.Message);
        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task LoginAsync_ReturnsUserForValidPasswordAndNullForInvalidCredentials()
    {
        await using var context = CreateContext();
        var user = CreateUser("01012345678", BCrypt.Net.BCrypt.HashPassword("StrongPass1!"));
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var service = new AuthService(context);

        var response = await service.LoginAsync(new LoginDto { Phone = user.Phone, Password = "StrongPass1!" });
        var invalidPassword = await service.LoginAsync(new LoginDto { Phone = user.Phone, Password = "wrong" });
        var unknownUser = await service.LoginAsync(new LoginDto { Phone = "01099999999", Password = "StrongPass1!" });

        Assert.NotNull(response);
        Assert.Equal(user.Id, response.UserId);
        Assert.Equal(user.Status, response.Status);
        Assert.Null(invalidPassword);
        Assert.Null(unknownUser);
    }

    [Fact]
    public async Task LoginWithGoogleAsync_NormalizesEmailAndUpdatesProfilePicture()
    {
        await using var context = CreateContext();
        var user = CreateUser("01012345678", "hash");
        user.Email = "user@example.com";
        context.Users.Add(user);
        await context.SaveChangesAsync();
        var service = new AuthService(context);

        var response = await service.LoginWithGoogleAsync(" USER@EXAMPLE.COM ", "Updated name", "https://example.test/profile.jpg");

        Assert.NotNull(response);
        Assert.Equal(user.Id, response.UserId);
        Assert.Equal("https://example.test/profile.jpg", user.ProfilePictureUrl);
        Assert.Null(await service.LoginWithGoogleAsync("missing@example.com", "Unknown", null));
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static User CreateUser(string phone, string passwordHash) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Existing user",
        Phone = phone,
        PasswordHash = passwordHash,
        Role = UserRole.Investor,
        Status = UserStatus.Active
    };
}
