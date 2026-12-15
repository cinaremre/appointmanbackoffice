using Rezervise.Application.Features.Neighborhoods.Queries.GetByDistrict;
using Rezervise.Domain.Entities;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// GET /api/Address/districts/{districtId}/neighborhoods: ilçe seçildiğinde
/// o ilçenin tüm mahalleleri (semt ayrımı olmadan) tek listede dönmeli.
/// Mahalleler ilçeye doğrudan bağlıdır; semti olmayan mahalleler de döner.
/// </summary>
public class GetNeighborhoodsByDistrictQueryHandlerTests
{
    private const int KadikoyId = 438;
    private const int BesiktasId = 439;

    [Fact]
    public async Task Handle_ShouldReturnAllNeighborhoodsOfDistrict()
    {
        var kadikoy = new District(KadikoyId, 34, "Kadıköy");

        var moda = new Neighborhood(51001, KadikoyId, 1984, "Moda");
        var caferagaMah = new Neighborhood(51002, KadikoyId, 1984, "Caferağa");
        var osmanagaMah = new Neighborhood(51003, KadikoyId, 1985, "Osmanağa");
        var baskaIlce = new Neighborhood(51004, BesiktasId, 2000, "Sinanpaşa");

        var sut = CreateSut(
            kadikoy,
            new[] { moda, caferagaMah, osmanagaMah, baskaIlce });

        var result = await sut.Handle(
            new GetNeighborhoodsByDistrictQuery { DistrictId = KadikoyId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Count);

        // Başka ilçenin mahallesi listeye girmez.
        Assert.DoesNotContain(result.Value, d => d.Id == 51004);

        // İsim sırasına göre döner ve semt kimliği korunur.
        Assert.Equal(new[] { "Caferağa", "Moda", "Osmanağa" }, result.Value.Select(d => d.Name).ToArray());
        Assert.All(result.Value, d => Assert.Equal(KadikoyId, d.DistrictId));
        Assert.Equal(1984, result.Value.Single(d => d.Id == 51002).LocalityId);
        Assert.Equal(1985, result.Value.Single(d => d.Id == 51003).LocalityId);
    }

    [Fact]
    public async Task Handle_ShouldIncludeNeighborhoodWithoutLocality()
    {
        var kadikoy = new District(KadikoyId, 34, "Kadıköy");
        var semtsizMahalle = new Neighborhood(51010, KadikoyId, null, "Semtsiz Mahalle");
        var semtliMahalle = new Neighborhood(51011, KadikoyId, 1984, "Moda");

        var sut = CreateSut(kadikoy, new[] { semtsizMahalle, semtliMahalle });

        var result = await sut.Handle(
            new GetNeighborhoodsByDistrictQuery { DistrictId = KadikoyId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        var dto = Assert.Single(result.Value, d => d.Id == 51010);
        Assert.Null(dto.LocalityId);
        Assert.Equal(KadikoyId, dto.DistrictId);
        Assert.Contains(result.Value, d => d.Id == 51011 && d.LocalityId == 1984);
    }

    [Fact]
    public async Task Handle_ShouldFilterInactive_WhenOnlyActiveRequested()
    {
        var kadikoy = new District(KadikoyId, 34, "Kadıköy");

        var aktif = new Neighborhood(51001, KadikoyId, 1984, "Moda");
        var pasif = new Neighborhood(51002, KadikoyId, 1984, "Eski Mahalle");
        pasif.Deactivate();

        var sut = CreateSut(kadikoy, new[] { aktif, pasif });

        var result = await sut.Handle(
            new GetNeighborhoodsByDistrictQuery { DistrictId = KadikoyId, OnlyActive = true },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal("Moda", dto.Name);
        Assert.True(dto.IsActive);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenDistrictDoesNotExist()
    {
        var sut = CreateSut(null, Array.Empty<Neighborhood>());

        var result = await sut.Handle(
            new GetNeighborhoodsByDistrictQuery { DistrictId = 999999 },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NOT_FOUND", result.Error!.Code);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenDistrictIdIsInvalid()
    {
        var sut = CreateSut(null, Array.Empty<Neighborhood>());

        var result = await sut.Handle(
            new GetNeighborhoodsByDistrictQuery { DistrictId = 0 },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BUSINESS_RULE_VIOLATION", result.Error!.Code);
    }

    private static GetNeighborhoodsByDistrictQueryHandler CreateSut(
        District? district,
        IEnumerable<Neighborhood> neighborhoods)
    {
        return new GetNeighborhoodsByDistrictQueryHandler(
            new FakeRepository<District>(district is null ? Array.Empty<District>() : new[] { district }),
            new FakeRepository<Neighborhood>(neighborhoods));
    }
}
