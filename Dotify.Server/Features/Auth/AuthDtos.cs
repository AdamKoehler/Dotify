namespace Dotify.Server.Features.Auth;

public record SignupRequest(string UserName, string Email, string Password);

public record LoginRequest(string UserName, string Password);

public record ConfirmEmailRequest(string UserId, string Token);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string UserId, string Token, string NewPassword);

public record MeDto(string UserName, string Email, bool IsAdmin, bool EmailConfirmed);

public record CsrfTokenDto(string Token);
