using PuntoMed.Modules.Identity.Domain;
using PuntoMed.Modules.Identity.Infrastructure.Persistence;
using Xunit;

namespace PuntoMed.Tests;

public sealed class IdentityEntitiesTests
{
    [Fact]
    public void ApplicationUser_generates_distinct_nonempty_ids()
    {
        var first = new ApplicationUser();
        var second = new ApplicationUser();

        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(Guid.Empty, second.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void ApplicationUser_starts_active()
    {
        Assert.True(new ApplicationUser().IsActive);
    }

    [Fact]
    public void Patient_generates_its_own_nonempty_id_and_preserves_user_id()
    {
        var userId = Guid.NewGuid();
        var first = new Patient(userId, "Ana");
        var second = new Patient(Guid.NewGuid(), "Eva");

        Assert.Equal(userId, first.UserId);
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(Guid.Empty, second.Id);
        Assert.NotEqual(userId, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Patient_rejects_empty_user_id()
    {
        Assert.Throws<ArgumentException>("userId", () => new Patient(Guid.Empty, "Ana"));
    }

    [Fact]
    public void Patient_rejects_null_display_name()
    {
        Assert.Throws<ArgumentNullException>("displayName", () => new Patient(Guid.NewGuid(), null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Patient_rejects_blank_display_name(string displayName)
    {
        Assert.Throws<ArgumentException>("displayName", () => new Patient(Guid.NewGuid(), displayName));
    }

    [Fact]
    public void Patient_trims_display_name()
    {
        var patient = new Patient(Guid.NewGuid(), "  Ana María  ");

        Assert.Equal("Ana María", patient.DisplayName);
    }
}
