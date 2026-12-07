using Microsoft.AspNetCore.Antiforgery;

namespace Dotify.Server.Common;

// Antiforgery middleware only validates endpoints carrying IAntiforgeryMetadata, and never
// rejects a JSON-bound body on its own, so /api enforces the double-submit pair here instead.
public sealed class AntiforgeryEndpointFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        if (IsSafeMethod(http.Request.Method))
        {
            return await next(context);
        }

        try
        {
            await antiforgery.ValidateRequestAsync(http);
        }
        catch (AntiforgeryValidationException)
        {
            return new Error(
                ErrorKind.Forbidden,
                "csrf_failed",
                "Missing or invalid antiforgery token.").ToHttpResult();
        }

        return await next(context);
    }

    private static bool IsSafeMethod(string method) =>
        HttpMethods.IsGet(method)
        || HttpMethods.IsHead(method)
        || HttpMethods.IsOptions(method)
        || HttpMethods.IsTrace(method);
}
