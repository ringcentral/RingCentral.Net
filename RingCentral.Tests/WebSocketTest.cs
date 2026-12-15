using System.Threading.Tasks;
using RingCentral.Net.WebSocket;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class WebSocketTest
{
    [Fact]
    public async Task SendAndReceive()
    {
        var rc = await ReusableRestClient.GetInstance();
        var webSocketExtension = new WebSocketExtension(new WebSocketOptions { debugMode = true });
        await rc.InstallExtension(webSocketExtension);
        var eventFilters = new[] { "/restapi/v1.0/account/~/extension/~/message-store" };
        var count = 0;
        await webSocketExtension.Subscribe(eventFilters, message => { count += 1; });
        var extInfo = await rc.Restapi().Account().Extension().Get();
        await rc.Restapi().Account().Extension().CompanyPager().Post(new CreateInternalTextMessageRequest
        {
            from = new PagerCallerInfoRequest { extensionNumber = extInfo.extensionNumber },
            to = new[] { new PagerCallerInfoRequest { extensionNumber = extInfo.extensionNumber } },
            text = "Hello world"
        });
        try
        {
            await Task.Delay(20000, TestContext.Current.CancellationToken);
            Assert.True(count > 0);
        }
        finally
        {
            webSocketExtension.enabled = false;
        }
    }

    [Fact]
    public async Task RevokeSubscription()
    {
        var rc = await ReusableRestClient.GetInstance();
        var webSocketExtension = new WebSocketExtension(new WebSocketOptions { debugMode = true });
        await rc.InstallExtension(webSocketExtension);
        var eventFilters = new[] { "/restapi/v1.0/account/~/extension/~/message-store" };
        var subscription = await webSocketExtension.Subscribe(eventFilters, message => { });
        webSocketExtension.RawMessageReceived += (sender, s) => { };
        try
        {
            await Task.Delay(5000, TestContext.Current.CancellationToken);
        }
        finally
        {
            webSocketExtension.enabled = false;
            await subscription.Revoke();
        }
    }
}