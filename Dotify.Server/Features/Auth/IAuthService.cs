using System.Security.Claims;
using Dotify.Server.Common;

namespace Dotify.Server.Features.Auth;

public interface IAuthService
{
    Task<Result<MeDto>> SignupAsync(SignupRequest request, CancellationToken ct);
    Task<Result<MeDto>> LoginAsync(LoginRequest request, CancellationToken ct);
    Task LogoutAsync(CancellationToken ct);
    Task<Result<MeDto>> GetCurrentUserAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct);
    Task<Result> ResendConfirmationAsync(ClaimsPrincipal principal, CancellationToken ct);

    Task<Result> ChangePasswordAsync(
        ClaimsPrincipal principal, ChangePasswordRequest request, CancellationToken ct);

    Task<Result> SendPasswordResetAsync(ForgotPasswordRequest request, CancellationToken ct);
    Task<Result> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);
}
