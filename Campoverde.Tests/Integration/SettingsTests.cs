using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using static Campoverde.Tests.Integration.StoreApiClient;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class SettingsTests(ApiFactory factory)
{
    private static object Body(string number) => new { whatsAppNumber = number, address = "Vía a la costa", openingHours = "9 a 17" };

    [Fact]
    public async Task OnlyAdminChangesSettings_AndEveryoneReadsThem()
    {
        var seller = (await factory.SignInAsync(RoleConstants.Sales)).Client;
        var admin = (await factory.SignInAsync(RoleConstants.Admin)).Client;

        Assert.Equal(HttpStatusCode.Forbidden, (await seller.PutAsJsonAsync("/api/v1/admin/settings", Body("593999999999"))).StatusCode);
        (await admin.PutAsJsonAsync("/api/v1/admin/settings", Body("593988887777"))).EnsureSuccessStatusCode();

        Assert.Equal("593988887777", (await factory.PublicAsync("settings")).GetProperty("whatsAppNumber").GetString());
        Assert.Contains(factory.Audit.Entries, e => e.Entity == "settings" && e.After!.Contains("593988887777"));
    }

    [Theory]
    [InlineData("+593 98 888")]
    [InlineData("abc")]
    [InlineData("12345")]
    public async Task WhatsAppNumber_MustBeDigitsWithCountryCode(string number)
    {
        var admin = (await factory.SignInAsync(RoleConstants.Admin)).Client;

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/v1/admin/settings", Body(number))).StatusCode);
    }
}
