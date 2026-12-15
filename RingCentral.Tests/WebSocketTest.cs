using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RingCentral.Net.WebSocket;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class WebSocketTest
{
    [Fact]
    public async Task SendAndReceive()
    {
        var timeout = TimeSpan.FromSeconds(30);
        var testCancellation = TestContext.Current.CancellationToken;
        var rc = await ReusableRestClient.GetInstance();
        var extInfo = await rc.Restapi().Account().Extension().Get();
        var webSocketExtension = new WebSocketExtension();
        await rc.InstallExtension(webSocketExtension);
        var eventFilters = new[] { "/restapi/v1.0/account/~/extension/~/message-store" };
        var messageIds = Channel.CreateUnbounded<long?>();
        try
        {
            await webSocketExtension.Subscribe(eventFilters, message =>
            {
                var notification = JsonConvert.DeserializeObject<MessageEvent>(message);
                foreach (var change in notification?.body?.changes ?? Array.Empty<MessageChanges>())
                foreach (var messageId in change.newMessageIds ?? Array.Empty<long?>())
                    messageIds.Writer.TryWrite(messageId);
            }).WaitAsync(timeout, testCancellation);

            await SendPagerAndWaitForNotification();

            var recovered = new TaskCompletionSource<RecoveryState>(TaskCreationOptions.RunContinuationsAsynchronously);
            webSocketExtension.MessageReceived += (_, message) =>
            {
                if (message.meta.type == MessageType.ConnectionDetails &&
                    message.body is JObject details && details["recoveryState"] != null)
                    recovered.TrySetResult(details.ToObject<ConnectionDetails>().recoveryState);
            };

            await webSocketExtension.Reconnect().WaitAsync(timeout, testCancellation);
            Assert.Equal(RecoveryState.Successful, await recovered.Task.WaitAsync(timeout, testCancellation));
            await SendPagerAndWaitForNotification();
        }
        finally
        {
            await webSocketExtension.Revoke().WaitAsync(timeout, CancellationToken.None);
        }

        async Task SendPagerAndWaitForNotification()
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
            cancellation.CancelAfter(timeout);
            var pager = await rc.Restapi().Account().Extension().CompanyPager().Post(new CreateInternalTextMessageRequest
            {
                from = new PagerCallerInfoRequest { extensionNumber = extInfo.extensionNumber },
                to = new[] { new PagerCallerInfoRequest { extensionNumber = extInfo.extensionNumber } },
                text = "Hello world"
            }, new RestRequestConfig { cancellationToken = cancellation.Token });
            Assert.NotNull(pager.id);
            while (await messageIds.Reader.ReadAsync(cancellation.Token) != pager.id)
            {
            }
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
