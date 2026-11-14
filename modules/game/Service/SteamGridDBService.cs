namespace SystemGameManager.Games.Service;

using System.Net.Http.Headers;
using System.Text.Json;
using SystemGameManager.Config;

class SteamGridDBService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly SteamGameGridDBConfig config = GlobalConfig.Settings.SteamGameGridDBConfig;

    public async Task<string?> GetGameGridImageUrlAsync(string gameName)
    {
        if (string.IsNullOrWhiteSpace(config.ApiKey))
            throw new InvalidOperationException("The SteamGridDB API key is not configured.");

        int? gameId;
        using (var searchResponse = await GetResponseAsync($"search/autocomplete/{Uri.EscapeDataString(gameName)}").ConfigureAwait(false))
        {
            if (!TryGetData(searchResponse.RootElement, out var games) || games.GetArrayLength() == 0)
                return null;

            var exactMatch = games.EnumerateArray().FirstOrDefault(game =>
                game.TryGetProperty("name", out var name)
                && name.ValueKind == JsonValueKind.String
                && string.Equals(name.GetString(), gameName, StringComparison.OrdinalIgnoreCase));

            if (exactMatch.ValueKind == JsonValueKind.Undefined)
            {
                var normalizedGameName = NormalizeGameName(gameName);
                exactMatch = games.EnumerateArray().FirstOrDefault(game =>
                    game.TryGetProperty("name", out var name)
                    && name.ValueKind == JsonValueKind.String
                    && NormalizeGameName(name.GetString() ?? string.Empty) == normalizedGameName);
            }

            var selectedGame = exactMatch.ValueKind == JsonValueKind.Undefined ? games[0] : exactMatch;
            gameId = selectedGame.TryGetProperty("id", out var id) && id.TryGetInt32(out var value)
                ? value
                : null;
        }

        if (gameId is null)
            return null;

        using var gridsResponse = await GetResponseAsync(
            $"grids/game/{gameId.Value}?dimensions=920x430&types=static&epilepsy=false&nsfw=false").ConfigureAwait(false);
        if (!TryGetData(gridsResponse.RootElement, out var grids))
            return null;

        foreach (var grid in grids.EnumerateArray())
        {
            if (!grid.TryGetProperty("url", out var urlElement)
                || urlElement.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var url = urlElement.GetString();
            if (Uri.TryCreate(url, UriKind.Absolute, out var imageUri)
                && (imageUri.Scheme == Uri.UriSchemeHttp || imageUri.Scheme == Uri.UriSchemeHttps))
            {
                return imageUri.AbsoluteUri;
            }
        }

        return null;
    }

    private static string NormalizeGameName(string gameName)
    {
        return new string(gameName
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray());
    }

    private async Task<JsonDocument> GetResponseAsync(string relativeUrl)
    {
        var baseUri = new Uri(config.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, relativeUrl));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey);

        using var response = await HttpClient.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var responseStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using (responseStream)
        {
            var document = await JsonDocument.ParseAsync(responseStream).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("success", out var success)
                || success.ValueKind != JsonValueKind.True)
            {
                document.Dispose();
                throw new HttpRequestException("SteamGridDB returned an unsuccessful response.");
            }

            return document;
        }
    }

    private static bool TryGetData(JsonElement response, out JsonElement data)
    {
        return response.TryGetProperty("data", out data)
            && data.ValueKind == JsonValueKind.Array;
    }
}
