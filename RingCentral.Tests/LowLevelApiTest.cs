using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class LowLevelApiTest
{
    [Fact]
    public async Task DifferentResponseTypes()
    {
        var rc = await ReusableRestClient.GetInstance();

        // return a definition type
        var country = await rc.Get<CountryInfoDictionaryModel>("/restapi/v1.0/dictionary/country/46");
        Assert.Equal("China", country.name);

        // return a string
        var str = await rc.Get<string>("/restapi/v1.0/dictionary/country/46");
        Assert.Contains("China", str);

        // return HttpResponseMessage
        var responseMessage = await rc.Get<HttpResponseMessage>("/restapi/v1.0/dictionary/country/46");
        Assert.Equal(HttpStatusCode.OK, responseMessage.StatusCode);

        // non-generic version
        var responseMessage2 = await rc.Get("/restapi/v1.0/dictionary/country/46");
        Assert.Equal(HttpStatusCode.OK, responseMessage2.StatusCode);
    }

    [Fact]
    public async Task GetExtensionInfo()
    {
        var rc = await ReusableRestClient.GetInstance();
        // normal way to get extension info
        var extInfo = await rc.Restapi().Account().Extension().Get();
        Assert.NotNull(extInfo.id);

        // low level way to get extension info + headers info
        var httpResponseMessage = await rc.Get(rc.Restapi().Account().Extension().Path());
        var headers = httpResponseMessage.Headers;
        Assert.NotNull(headers);
        var responseBodyStr = await httpResponseMessage.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(responseBodyStr);
        extInfo = JsonConvert.DeserializeObject<GetExtensionInfoResponse>(responseBodyStr);
        Assert.NotNull(extInfo.id);
    }
}