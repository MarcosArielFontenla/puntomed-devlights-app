using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PuntoMed.API.Authentication;

internal sealed class AuthBodyLimitAttribute : Attribute, IAsyncResourceFilter
{
    private const int MaxBodyBytes = 8 * 1024;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > MaxBodyBytes)
        {
            Reject(context);
            return;
        }

        // Las solicitudes sin Content-Length también tienen un límite antes de deserializar el JSON.
        if (request.ContentLength is null)
        {
            request.EnableBuffering();
            var buffer = new byte[MaxBodyBytes + 1];
            var read = await request.Body.ReadAtLeastAsync(buffer, buffer.Length,
                throwOnEndOfStream: false, cancellationToken: context.HttpContext.RequestAborted);
            if (read > MaxBodyBytes)
            {
                Reject(context);
                return;
            }
            request.Body.Position = 0;
        }

        await next();
    }

    private static void Reject(ResourceExecutingContext context)
    {
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status413PayloadTooLarge,
            Title = "La solicitud supera el máximo de 8 KiB.",
        }) { StatusCode = StatusCodes.Status413PayloadTooLarge, ContentTypes = { "application/problem+json" } };
    }
}
