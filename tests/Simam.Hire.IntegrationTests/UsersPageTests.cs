// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.IntegrationTests;

/// <summary>The user form on the system dashboard: people stay active unless someone unticks the box.</summary>
public sealed class UsersPageTests(HireApp app)
{
    [Fact]
    public async Task Editing_a_user_leaves_them_active_until_the_box_is_unticked()
    {
        using var client = await app.SignedInAsAsync(Roles.Administrator);
        var email = $"test-{Guid.NewGuid():N}@kestrelmoor.example";
        var depotId = await app.WithDbAsync(db => db.Depots.OrderBy(d => d.Id).Select(d => d.Id).FirstAsync());
        Dictionary<string, string> Form(string name, bool active) => new()
        {
            ["Form.DisplayName"] = name,
            ["Form.Email"] = email,
            ["Form.Role"] = Roles.Counter,
            ["Form.DepotId"] = depotId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Form.IsActive"] = active ? "true" : "false",
        };

        await client.FollowAsync(await client.PostFormAsync("/system/users/create", "/system/users/create", Form("Test Person", active: true)));
        var user = await app.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Email == email));
        user.IsActive.ShouldBeTrue();

        var edit = $"/system/users/edit/{user.Id}";
        await client.FollowAsync(await client.PostFormAsync(edit, edit, Form("Test Person-Jones", active: true)));
        user = await app.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Email == email));
        user.DisplayName.ShouldBe("Test Person-Jones");
        user.IsActive.ShouldBeTrue();

        await client.FollowAsync(await client.PostFormAsync(edit, edit, Form("Test Person-Jones", active: false)));
        (await app.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.IsActive).SingleAsync())).ShouldBeFalse();
    }
}
