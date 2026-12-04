namespace SmartHomeModule;

using SystemGameManager.Config;
using SystemGameManager.PluginManager;


public sealed class SmarthomeModule
{
    private readonly string _baseUrl;
    private readonly string _apiKey;
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public SmarthomeModule()
    {
        _baseUrl = GlobalConfig.Settings.SmarthomeApiConfig.BaseUrl;
        _apiKey = GlobalConfig.Settings.SmarthomeApiConfig.ApiKey;
    }

    public async Task StartAsync(PluginContext context, CancellationToken cancellationToken)
    {
        await SendDeviceInfoAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public async Task SendDeviceInfoAsync(CancellationToken cancellationToken = default)
    {
        var publisherUuid = await Task.Run(PcInfoController.GetPublisherUuid, cancellationToken);
        if (string.IsNullOrEmpty(publisherUuid))
        {
            throw new InvalidOperationException("Publisher UUID is null or empty.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_baseUrl.TrimEnd('/')}/receiveSystemGameManagerData?device_id={Uri.EscapeDataString(publisherUuid)}"
        );
        request.Headers.Add("Api-Key", _apiKey);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        string responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        string contentType = response.Content.Headers.ContentType?.ToString() ?? "unknown";
        if (!response.IsSuccessStatusCode)
        {
            string endpoint = request.RequestUri?.GetLeftPart(UriPartial.Path) ?? "unknown endpoint";
            throw new HttpRequestException(
                $"SmartHome API returned {(int)response.StatusCode} ({response.StatusCode}) for {endpoint}. "
                + $"Content-Type: {contentType}. Response body: {responseContent}",
                inner: null,
                statusCode: response.StatusCode);
        }

        Console.WriteLine(
            $"SmartHome API returned {(int)response.StatusCode} ({response.StatusCode}). "
            + $"Content-Type: {contentType}. Response body: {responseContent}");
    }
}