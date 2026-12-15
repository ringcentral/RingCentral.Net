using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

/// <summary>
///     Test v2 of APIs, such as /restapi/v2/account/~
/// </summary>
[Collection("Sequential")]
public class V2Test
{
    [Fact]
    public async Task GetAccountInfo()
    {
        var rc = await ReusableRestClient.GetInstance();

        var path = rc.Restapi().V2().Accounts().Path();
        Assert.Equal("/restapi/v2/accounts/~", path);

        var accountInfo2 = await rc.Restapi().Account().Get();
        Assert.NotNull(accountInfo2);

        var accountInfo = await rc.Restapi().V2().Accounts().Get();
        Assert.NotNull(accountInfo);
    }
}