namespace Dotify.Server.Features.Auth;

public static class AuthRateLimitPolicies
{
    public const string Login = "auth-login";
    public const string Signup = "auth-signup";

    // Registered now, attached when their endpoints arrive: #43 and #42.
    public const string PasswordReset = "auth-password-reset";
    public const string ConfirmationResend = "auth-confirmation-resend";
}
