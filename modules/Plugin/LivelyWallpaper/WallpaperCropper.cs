namespace SystemGameManager.Plugin;

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using SystemGameManager.Handler;

/// <summary>
/// Schneidet Wallpaper, die kein 16:9 haben (z.B. über mehrere Bildschirme gestreckte Bilder),
/// auf einen einzelnen Bildschirm zu und legt das Ergebnis im Cache ab.
/// </summary>
public static class WallpaperCropper
{
    public static readonly string[] SupportedExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp" };

    private const double TargetAspect = 16.0 / 9.0;
    private const double AspectTolerance = 0.02;
    private const double SpanMatchTolerance = 0.05;
    private const long MaximumRemoteImageBytes = 30 * 1024 * 1024;
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromDays(30);
    private static readonly HttpClient RemoteImageHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };
    private static readonly object RemoteImageCacheLock = new();

    public static bool IsRemoteImageUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public static bool IsSupportedImage(string? path)
    {
        return !string.IsNullOrWhiteSpace(path)
            && SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gibt den Pfad zurück, der an Lively übergeben werden soll (Original oder zugeschnittene Kopie).
    /// </summary>
    public static string PrepareForMonitor(string path, int monitorNumber)
    {
        try
        {
            var isKnownExtension = IsSupportedImage(path);
            if (isKnownExtension && Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }

            using var image = Image.FromFile(path);
            var cropRect = GetCropRectangle(image.Width, image.Height, monitorNumber);
            if (cropRect is null && isKnownExtension)
            {
                return path;
            }

            var rect = cropRect ?? new Rectangle(0, 0, image.Width, image.Height);
            var cachePath = GetCachePath(path, monitorNumber, rect);
            if (File.Exists(cachePath))
            {
                return cachePath;
            }

            using var cropped = new Bitmap(rect.Width, rect.Height);
            using (var graphics = Graphics.FromImage(cropped))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(image, new Rectangle(0, 0, rect.Width, rect.Height), rect, GraphicsUnit.Pixel);
            }

            cropped.Save(cachePath, ImageFormat.Png);
            return cachePath;
        }
        catch (Exception ex)
        {
            // Z.B. webp, das System.Drawing nicht lesen kann: dann das Original verwenden.
            mlog($"Could not crop wallpaper '{path}': {ex.Message}");
            return path;
        }
    }

    public static string CacheRemoteImage(string remoteUrl)
    {
        if (!Uri.TryCreate(remoteUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !IsSteamGridDBImageUri(uri))
        {
            throw new InvalidOperationException("Only HTTPS SteamGridDB image URLs can be cached as wallpapers.");
        }

        lock (RemoteImageCacheLock)
        {
            var cacheFolder = GetCacheFolder();
            Directory.CreateDirectory(cacheFolder);

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
            var cachedPath = Directory.EnumerateFiles(cacheFolder, $"remote-{hash}.*")
                .FirstOrDefault(path => SupportedExtensions.Contains(
                    Path.GetExtension(path),
                    StringComparer.OrdinalIgnoreCase));
            if (cachedPath is not null)
            {
                File.SetLastWriteTimeUtc(cachedPath, DateTime.UtcNow);
                return cachedPath;
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var response = RemoteImageHttpClient
                .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .GetAwaiter()
                .GetResult();
            response.EnsureSuccessStatusCode();

            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType is not null && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SteamGridDB returned content that is not an image.");

            if (response.Content.Headers.ContentLength is long contentLength
                && contentLength > MaximumRemoteImageBytes)
                throw new InvalidDataException("SteamGridDB wallpaper image exceeds the cache size limit.");

            var extension = GetRemoteImageExtension(uri, contentType);
            var destinationPath = Path.Combine(cacheFolder, $"remote-{hash}{extension}");
            var temporaryPath = destinationPath + ".tmp";

            try
            {
                using var source = response.Content.ReadAsStream();
                using (var destination = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long totalBytes = 0;
                    int bytesRead;
                    while ((bytesRead = source
                        .ReadAsync(buffer.AsMemory(), timeout.Token)
                        .AsTask()
                        .GetAwaiter()
                        .GetResult()) > 0)
                    {
                        totalBytes += bytesRead;
                        if (totalBytes > MaximumRemoteImageBytes)
                            throw new InvalidDataException("SteamGridDB wallpaper image exceeds the cache size limit.");

                        destination.Write(buffer, 0, bytesRead);
                    }

                    if (totalBytes == 0)
                        throw new InvalidDataException("SteamGridDB returned an empty wallpaper image.");
                }

                File.Move(temporaryPath, destinationPath, true);
                return destinationPath;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }
    }

    public static void CleanupExpiredCache()
    {
        var cacheFolder = GetCacheFolder();
        if (!Directory.Exists(cacheFolder))
            return;

        var expiration = DateTime.UtcNow - CacheExpiration;
        foreach (var filePath in Directory.EnumerateFiles(cacheFolder))
        {
            if (File.GetLastWriteTimeUtc(filePath) < expiration)
                File.Delete(filePath);
        }
    }

    private static Rectangle? GetCropRectangle(int width, int height, int monitorNumber)
    {
        double imageAspect = (double)width / height;
        if (Math.Abs(imageAspect - TargetAspect) / TargetAspect <= AspectTolerance)
        {
            return null;
        }

        var spanRect = GetSpanRectangle(width, height, imageAspect, monitorNumber);
        if (spanRect is not null)
        {
            return spanRect;
        }

        // Mittiger 16:9-Ausschnitt
        if (imageAspect > TargetAspect)
        {
            int cropWidth = (int)Math.Round(height * TargetAspect);
            return new Rectangle((width - cropWidth) / 2, 0, cropWidth, height);
        }

        int cropHeight = (int)Math.Round(width / TargetAspect);
        return new Rectangle(0, (height - cropHeight) / 2, width, cropHeight);
    }

    // Passt das Bild zur Gesamtfläche aller Bildschirme, ist es vermutlich darüber gestreckt:
    // dann wird der Bereich des gewünschten Bildschirms ausgeschnitten.
    private static Rectangle? GetSpanRectangle(int width, int height, double imageAspect, int monitorNumber)
    {
        var screens = Screen.AllScreens;
        if (screens.Length < 2)
        {
            return null;
        }

        var virtualScreen = SystemInformation.VirtualScreen;
        double virtualAspect = (double)virtualScreen.Width / virtualScreen.Height;
        if (Math.Abs(imageAspect - virtualAspect) / virtualAspect > SpanMatchTolerance)
        {
            return null;
        }

        var screen = FindScreen(screens, monitorNumber);
        double scaleX = (double)width / virtualScreen.Width;
        double scaleY = (double)height / virtualScreen.Height;
        var rect = new Rectangle(
            (int)Math.Round((screen.Bounds.Left - virtualScreen.Left) * scaleX),
            (int)Math.Round((screen.Bounds.Top - virtualScreen.Top) * scaleY),
            (int)Math.Round(screen.Bounds.Width * scaleX),
            (int)Math.Round(screen.Bounds.Height * scaleY));

        rect.Intersect(new Rectangle(0, 0, width, height));
        return rect.Width > 0 && rect.Height > 0 ? rect : null;
    }

    private static Screen FindScreen(Screen[] screens, int monitorNumber)
    {
        foreach (var screen in screens)
        {
            var digits = new string(screen.DeviceName.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var number) && number == monitorNumber)
            {
                return screen;
            }
        }

        return screens[Math.Clamp(monitorNumber - 1, 0, screens.Length - 1)];
    }

    private static string GetCachePath(string path, int monitorNumber, Rectangle rect)
    {
        var cacheFolder = GetCacheFolder();
        Directory.CreateDirectory(cacheFolder);

        var key = $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{monitorNumber}|{rect}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24];
        return Path.Combine(cacheFolder, $"{hash}.png");
    }

    private static string GetCacheFolder()
    {
        return Path.Combine(GetAppdataPath(), "wallpaper-cache");
    }

    private static bool IsSteamGridDBImageUri(Uri uri)
    {
        var host = uri.Host;
        return host.Equals("steamgriddb.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".steamgriddb.com", StringComparison.OrdinalIgnoreCase)
            || (host.Equals("s3.amazonaws.com", StringComparison.OrdinalIgnoreCase)
                && uri.AbsolutePath.StartsWith("/steamgriddb/", StringComparison.OrdinalIgnoreCase));
    }

    private static string GetRemoteImageExtension(Uri uri, string? contentType)
    {
        var extension = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        if (!SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            extension = contentType?.ToLowerInvariant() switch
            {
                "image/jpeg" => ".jpg",
                "image/png" => ".png",
                "image/webp" => ".webp",
                "image/gif" => ".gif",
                "image/bmp" or "image/x-ms-bmp" => ".bmp",
                _ => string.Empty
            };
        }

        if (!SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("SteamGridDB returned an unsupported image format.");

        return extension;
    }
}
