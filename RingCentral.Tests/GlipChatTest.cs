using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class GlipChatTest
{
    [Fact]
    public async Task GetEveryOneTeam()
    {
        var rc = await ReusableRestClient.GetInstance();
        var result = await rc.TeamMessaging().V1().Chats()
            .List(new ListGlipChatsNewParameters { type = new[] { "Everyone" } });
        Assert.Single(result.records);
    }
}