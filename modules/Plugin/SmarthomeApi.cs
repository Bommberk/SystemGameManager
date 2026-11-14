namespace SystemGameManager.Plugin;

class SmarthomeApi
{
    private readonly string _baseUrl;
    private readonly string _apiKey;

    public SmarthomeApi()
    {
        _baseUrl = GlobalConfig.Settings.SmarthomeApiConfig.BaseUrl;
        _apiKey = GlobalConfig.Settings.SmarthomeApiConfig.ApiKey;
    }

    public async Task<string> SendDeviceInfoAsync()
    {
        var pcInfo = new PcInfoController();
        var publisherUuid = pcInfo.PublisherUUID;
        if(string.IsNullOrEmpty(publisherUuid))
        {
            throw new InvalidOperationException("Publisher UUID is null or empty.");
        }
        HttpClient client = new HttpClient();
        HttpRequestMessage request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_baseUrl}/receiveSystemGameManagerData?device_id={publisherUuid}"
        );
        request.Headers.Add("Api-Key", _apiKey);
        var response = await client.SendAsync(request);
        return await response.Content.ReadAsStringAsync();
    }
}