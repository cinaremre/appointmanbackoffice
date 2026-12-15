using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;

namespace Rezervise.Tests.Domain;

/// <summary>
/// Mahalle ilçeye doğrudan bağlıdır; semt (locality) opsiyoneldir.
/// </summary>
public class NeighborhoodTests
{
    [Fact]
    public void Constructor_ShouldAllowNullLocality()
    {
        var neighborhood = new Neighborhood(438, "Semtsiz Mahalle");

        Assert.Equal(438, neighborhood.DistrictId);
        Assert.Null(neighborhood.LocalityId);
        Assert.Equal("Semtsiz Mahalle", neighborhood.Name);
        Assert.True(neighborhood.IsActive);
    }

    [Fact]
    public void SeedConstructor_ShouldKeepIdsAndAllowNullLocality()
    {
        var neighborhood = new Neighborhood(51010, 438, null, "Semtsiz Mahalle");

        Assert.Equal(51010, neighborhood.Id);
        Assert.Equal(438, neighborhood.DistrictId);
        Assert.Null(neighborhood.LocalityId);
    }

    [Fact]
    public void SeedConstructor_ShouldKeepLocalityWhenProvided()
    {
        var neighborhood = new Neighborhood(51011, 438, 1984, "Moda");

        Assert.Equal(1984, neighborhood.LocalityId);
        Assert.Equal(438, neighborhood.DistrictId);
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenDistrictIdIsInvalid()
    {
        Assert.Throws<DomainException>(() => new Neighborhood(0, "Moda"));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenLocalityIdIsNonPositive()
    {
        Assert.Throws<DomainException>(() => new Neighborhood(438, "Moda", 0));
    }

    [Fact]
    public void SetLocality_ShouldAllowClearing()
    {
        var neighborhood = new Neighborhood(438, "Moda", 1984);

        neighborhood.SetLocality(null);

        Assert.Null(neighborhood.LocalityId);
    }
}
