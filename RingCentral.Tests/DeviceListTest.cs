using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class DeviceListTest
{
    [Fact]
    public async Task GetDeviceList()
    {
        var rc = await ReusableRestClient.GetInstance();
        var r = await rc.Get("/restapi/v1.0/account/~/device");
        var str = await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(str);
    }
}