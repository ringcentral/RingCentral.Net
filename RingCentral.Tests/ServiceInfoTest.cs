using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class ServiceInfoTest
{
    [Fact]
    public async Task ServiceInfo()
    {
        var rc = await ReusableRestClient.GetInstance();

        // account service-info
        var account = rc.Restapi().Account();
        var accountServiceInfo = await account.ServiceInfo().Get();
        var faxReceiving = accountServiceInfo.serviceFeatures.First(item => item.featureName == "FaxReceiving")
            .enabled;
        Assert.True(faxReceiving);

        // meetings api is being deprecated

        // // meeting service-info
        // var meetingServiceInfo = await account.Extension().Meeting().ServiceInfo().Get();
        // Assert.NotNull(meetingServiceInfo);
        // Assert.StartsWith("http", meetingServiceInfo.uri);
    }
}