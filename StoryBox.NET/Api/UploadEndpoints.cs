using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using StoryBox.Core;
using StoryBox.Core.Library;

namespace StoryBox.NET.Api;

public static class UploadEndpoints
{
    /// <summary>
    /// <c>PUT /api/audiobooks/{id}/tracks/{fileName}?overwrite=false</c> – body is the raw file.
    /// Streamed to disk; used by <c>wwwroot/js/upload.js</c> (plain HTTP is much faster than SignalR).
    /// </summary>
    public static IEndpointRouteBuilder MapUploadEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/api/audiobooks/{id:int}/tracks/{fileName}", UploadTrackAsync)
            .DisableAntiforgery();
        return endpoints;
    }

    private static async Task<IResult> UploadTrackAsync(
        int id,
        string fileName,
        bool? overwrite,
        HttpContext context,
        AudiobookService audiobooks,
        IOptions<LibraryOptions> options,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        // Raise the request size limit for this endpoint only (small slack above the file limit).
        var maxBytes = (long)options.Value.MaxUploadMb * 1024 * 1024;
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = maxBytes + (1024 * 1024);
        }

        try
        {
            await audiobooks.AddTrackAsync(
                id, fileName, context.Request.Body, context.Request.ContentLength, overwrite ?? false, cancellationToken);
            return Results.Text(CoreText.Format("Upload.Done", fileName), statusCode: StatusCodes.Status201Created);
        }
        catch (TrackUploadException ex)
        {
            var status = ex.Error switch
            {
                TrackUploadError.InvalidName => StatusCodes.Status400BadRequest,
                TrackUploadError.AlreadyExists => StatusCodes.Status409Conflict,
                TrackUploadError.AudiobookNotFound => StatusCodes.Status404NotFound,
                TrackUploadError.TooLarge => StatusCodes.Status413PayloadTooLarge,
                TrackUploadError.DiskFull => StatusCodes.Status507InsufficientStorage,
                _ => StatusCodes.Status400BadRequest,
            };
            return Results.Text(ex.Message, statusCode: status);
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.Text(CoreText.Format("Upload.TooLarge", fileName, options.Value.MaxUploadMb), statusCode: ex.StatusCode);
        }
        catch (IOException ex) when (!cancellationToken.IsCancellationRequested)
        {
            loggerFactory.CreateLogger(typeof(UploadEndpoints)).LogError(ex, "Upload of {File} failed", fileName);
            return Results.Text(CoreText.Format("Upload.SaveFailed", ex.Message), statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
