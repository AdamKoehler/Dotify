using System.Security.Claims;
using Dotify.Server.Common;
using Dotify.Server.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Dotify.Server.Features.Auth;

public class AuthService(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IPasswordHasher<AppUser> passwordHasher,
    IOptions<DotifyOptions> options,
    AuthLinkBuilder links,
    IEmailSender emails,
    ILogger<AuthService> logger) : IAuthService
{
    private static Error InvalidCredentials() =>
        new(ErrorKind.Unauthorized, "invalid_credentials", "Incorrect username or password.");

    private static Error InvalidToken() =>
        new(ErrorKind.Validation, "invalid_token", "That link is invalid or has expired.");

    private static string? _dummyPasswordHash;

    public async Task<Result<MeDto>> SignupAsync(SignupRequest request, CancellationToken ct)
    {
        if (MissingFields(
                (nameof(SignupRequest.UserName), request.UserName),
                (nameof(SignupRequest.Email), request.Email),
                (nameof(SignupRequest.Password), request.Password)) is { } missing)
        {
            return Result<MeDto>.Fail(missing);
        }

        // Unreserved, a squatted admin name gets granted Admin by the next seed.
        var reservedAdminName = options.Value.Admin.UserName;
        if (!string.IsNullOrWhiteSpace(reservedAdminName) &&
            string.Equals(request.UserName, reservedAdminName, StringComparison.OrdinalIgnoreCase))
        {
            return Result<MeDto>.Fail(
                new Error(ErrorKind.Conflict, "username_taken", "That username is taken."));
        }

        var user = new AppUser { UserName = request.UserName, Email = request.Email };

        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            return Result<MeDto>.Fail(FromIdentityErrors(created));
        }

        await signIn.SignInAsync(user, isPersistent: true);
        await SendConfirmationEmailAsync(user, ct);

        return Result<MeDto>.Ok(await DescribeAsync(user));
    }

    public async Task<Result<MeDto>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        if (MissingFields(
                (nameof(LoginRequest.UserName), request.UserName),
                (nameof(LoginRequest.Password), request.Password)) is { } missing)
        {
            return Result<MeDto>.Fail(missing);
        }

        var user = await users.FindByNameAsync(request.UserName);
        if (user is null)
        {
            // Do not delete: equalizes PBKDF2 cost so unknown users can't be timed out.
            _dummyPasswordHash ??= passwordHasher.HashPassword(new AppUser(), Guid.NewGuid().ToString());
            passwordHasher.VerifyHashedPassword(new AppUser(), _dummyPasswordHash, request.Password);
            return Result<MeDto>.Fail(InvalidCredentials());
        }

        var result = await signIn.PasswordSignInAsync(
            user, request.Password, isPersistent: true, lockoutOnFailure: true);

        // Must precede the generic failure branch, or a locked account reports 401 instead.
        if (result.IsLockedOut)
        {
            return Result<MeDto>.Fail(new Error(
                ErrorKind.Locked,
                "account_locked",
                "Too many failed attempts. Try again later."));
        }

        if (!result.Succeeded)
        {
            return Result<MeDto>.Fail(InvalidCredentials());
        }

        return Result<MeDto>.Ok(await DescribeAsync(user));
    }

    public Task LogoutAsync(CancellationToken ct) => signIn.SignOutAsync();

    public async Task<Result<MeDto>> GetCurrentUserAsync(
        ClaimsPrincipal principal, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return Result<MeDto>.Fail(
                new Error(ErrorKind.Unauthorized, "not_authenticated", "Not signed in."));
        }

        return Result<MeDto>.Ok(await DescribeAsync(user));
    }

    public async Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct)
    {
        if (MissingFields(
                (nameof(ConfirmEmailRequest.UserId), request.UserId),
                (nameof(ConfirmEmailRequest.Token), request.Token)) is { } missing)
        {
            return Result.Fail(missing);
        }

        // An unknown id reports the same invalid_token as a bad one; a 404 here would turn
        // the endpoint into a user-id oracle.
        var user = await users.FindByIdAsync(request.UserId);
        if (user is null)
        {
            return Result.Fail(InvalidToken());
        }

        var confirmed = await users.ConfirmEmailAsync(user, request.Token);

        return confirmed.Succeeded ? Result.Ok() : Result.Fail(InvalidToken());
    }

    public async Task<Result> ResendConfirmationAsync(
        ClaimsPrincipal principal, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null)
        {
            return Result.Fail(
                new Error(ErrorKind.Unauthorized, "not_authenticated", "Not signed in."));
        }

        // Idempotent, and it keeps confirmation state out of the status code.
        if (user.EmailConfirmed)
        {
            return Result.Ok();
        }

        await SendConfirmationEmailAsync(user, ct);

        return Result.Ok();
    }

    private async Task SendConfirmationEmailAsync(AppUser user, CancellationToken ct)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = links.ConfirmEmail(user.Id, token);

        var body =
            $"""
            Welcome to Dotify.

            Confirm your email address by opening this link:

            {link}

            The link expires in 24 hours.
            """;

        // IEmailSender has no failure channel, and the account already exists by this point.
        // Letting a transport fault escape would report 500 for a signup that succeeded.
        try
        {
            await emails.SendAsync(user.Email!, "Confirm your Dotify email address", body, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send the confirmation email to {UserId}.", user.Id);
        }
    }

    private async Task<MeDto> DescribeAsync(AppUser user) => new(
        user.UserName!,
        user.Email ?? string.Empty,
        await users.IsInRoleAsync(user, AdminSeeder.AdminRole),
        user.EmailConfirmed);

    private static Error? MissingFields(params (string Field, string? Value)[] members)
    {
        var fields = members
            .Where(m => string.IsNullOrWhiteSpace(m.Value))
            .ToDictionary(m => m.Field, _ => new[] { "This field is required." });

        return fields.Count == 0
            ? null
            : new Error(
                ErrorKind.Validation, "invalid_input", "The submitted values are not valid.", fields);
    }

    private static Error FromIdentityErrors(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return new Error(ErrorKind.Conflict, "username_taken", "That username is taken.");
        }

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return new Error(ErrorKind.Conflict, "email_taken", "That email is already registered.");
        }

        var fields = result.Errors
            .GroupBy(FieldFor)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

        return new Error(
            ErrorKind.Validation, "invalid_input", "The submitted values are not valid.", fields);
    }

    private static string FieldFor(IdentityError error) => error.Code switch
    {
        var c when c.StartsWith("Password", StringComparison.Ordinal) => nameof(SignupRequest.Password),
        var c when c.Contains("UserName", StringComparison.Ordinal) => nameof(SignupRequest.UserName),
        var c when c.Contains("Email", StringComparison.Ordinal) => nameof(SignupRequest.Email),
        _ => "General"
    };
}
