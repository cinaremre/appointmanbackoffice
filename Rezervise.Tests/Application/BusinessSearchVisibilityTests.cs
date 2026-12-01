using Rezervise.Application.Features.Admin.Businesses.Commands.ApproveBusinessByAdmin;
using Rezervise.Application.Features.Businesses.Commands.CreateBusiness;
using Rezervise.Application.Features.Businesses.Queries.SearchBusinesses;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// İşletme arama görünürlüğü: onay → görünürlük, kategori filtre eşleşmesi ve
/// kategori ataması kuralları.
/// </summary>
public class BusinessSearchVisibilityTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BeautyRootId = Guid.Parse("b1000001-0000-0000-0000-000000000000");
    private static readonly Guid BarberSubId = Guid.Parse("a1000001-0000-0000-0000-000000000001");

    private static SearchBusinessesQueryHandler CreateSearchHandler(
        IEnumerable<Business> businesses,
        IEnumerable<BusinessCategory> categories)
        => new(
            new FakeRepository<Business>(businesses),
            new FakeRepository<User>(),
            new FakeRepository<City>(),
            new FakeRepository<BusinessCategory>(categories));

    private static BusinessCategory BeautyRoot()
        => new(BeautyRootId, "Güzellik ve Kişisel Bakım", 1, EnumBusinessType.Barber);

    private static BusinessCategory BarberSub(BusinessCategory root)
    {
        var sub = new BusinessCategory(BarberSubId, "Berber", 1, EnumBusinessType.Barber);
        sub.SetParentCategory(root);
        return sub;
    }

    [Fact]
    public async Task Search_ShouldIncludeApprovedBusiness_EvenWhenNotVerified()
    {
        // Onaylı ve aktif ama IsVerified=false olan işletme görünür olmalı.
        var business = TestData.NewBusiness(OwnerId);
        var handler = CreateSearchHandler(new[] { business }, new[] { BeautyRoot() });

        var result = await handler.Handle(
            new SearchBusinessesQuery { CityId = 34 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
        Assert.Equal(business.Id, result.Value![0].Id);
    }

    [Fact]
    public async Task Search_ShouldExcludeUnapprovedBusiness()
    {
        var business = TestData.NewBusiness(OwnerId, approved: false);
        var handler = CreateSearchHandler(new[] { business }, new[] { BeautyRoot() });

        var result = await handler.Handle(
            new SearchBusinessesQuery { CityId = 34 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public async Task Search_ByRootCategory_ShouldIncludeBusinessWithoutCategory()
    {
        // Kategori atanmamış (CategoryId=null) eski kayıt, işletme tipi üzerinden
        // kök kategori filtresiyle eşleşmelidir.
        var business = TestData.NewBusiness(OwnerId);
        var root = BeautyRoot();
        var handler = CreateSearchHandler(new[] { business }, new[] { root, BarberSub(root) });

        var result = await handler.Handle(
            new SearchBusinessesQuery { CityId = 34, CategoryId = BeautyRootId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
        Assert.Equal(business.Id, result.Value![0].Id);
    }

    [Fact]
    public async Task Search_BySubCategory_ShouldIncludeBusinessMatchingType()
    {
        var business = TestData.NewBusiness(OwnerId);
        var root = BeautyRoot();
        var handler = CreateSearchHandler(new[] { business }, new[] { root, BarberSub(root) });

        var result = await handler.Handle(
            new SearchBusinessesQuery { CityId = 34, CategoryId = BarberSubId },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    [Fact]
    public async Task CreateBusiness_ShouldAssignRootCategoryByBusinessType()
    {
        var root = BeautyRoot();
        var businessRepo = new FakeRepository<Business>();
        var handler = new CreateBusinessCommandHandler(
            businessRepo,
            new FakeRepository<User>(new[] { TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner) }),
            new FakeRepository<BusinessCategory>(new[] { root }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(
            new CreateBusinessCommand
            {
                Name = "Afyon Güzellik",
                BusinessType = EnumBusinessType.Barber,
                Address = new Address(3, 35, "Test Sokak", "03000"),
                PhoneNumber = new PhoneNumber("+905550000000"),
                Email = new Email("afyon@test.com"),
                OwnerId = OwnerId
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var created = Assert.Single(businessRepo.Items);
        Assert.Equal(root.Id, created.CategoryId);
    }

    [Fact]
    public async Task ApproveBusiness_ShouldVerifyBusiness()
    {
        var business = TestData.NewBusiness(OwnerId, approved: false);
        var notifications = new FakeRepository<Notification>();
        var auditSink = new TestAdminAuditSink();

        var handler = new ApproveBusinessByAdminCommandHandler(
            new FakeRepository<Business>(new[] { business }),
            notifications,
            new FakeUnitOfWork(),
            TestCurrentUserService.For(Guid.NewGuid(), "PlatformAdmin"),
            auditSink,
            new TestAdminAuditContext());

        var result = await handler.Handle(
            new ApproveBusinessByAdminCommand { BusinessId = business.Id, Reason = "Belgeler tamam" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(business.IsApproved);
        Assert.True(business.IsVerified);
    }
}
