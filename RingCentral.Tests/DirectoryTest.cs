using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class DirectoryTest
{
    [Fact]
    public async Task FetchDirectory()
    {
        var rc = await ReusableRestClient.GetInstance();
        var directoryResource = await rc.Restapi().Account().Directory().Entries().List();
        var sites = directoryResource.records.Select(r => r.site).ToArray();
    }
}