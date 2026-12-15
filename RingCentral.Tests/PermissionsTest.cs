using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class PermissionsTest
{
    [Fact]
    public async Task GetPermissions()
    {
        var rc = await ReusableRestClient.GetInstance();

        var str = await rc.Get<string>("/restapi/v1.0/dictionary/permission/HUD");
        Assert.Contains("HUD", str);
    }
}