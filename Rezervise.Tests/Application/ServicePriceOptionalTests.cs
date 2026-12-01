using Rezervise.Application.Features.Services.Commands.CreateService;
using Rezervise.Application.Features.Services.Commands.UpdateService;
using Rezervise.Application.Features.Services.Queries.GetServicesByBusiness;
using Rezervise.Application.Features.Services.Queries.SearchServices;
using Rezervise.Domain.Entities;
using Rezervise.Domain.ValueObjects;
using Rezervise.Tests;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Hizmet fiyatı opsiyoneldir: fiyat gönderilmeden hizmet tanımlanabilir.
/// Fiyatsız hizmetler yönetim ekranlarında görünür, ancak kasa/satış ve
/// müşteri listelerinde (fiyat seçilemeyeceği için) döndürülmez.
/// </summary>
public class ServicePriceOptionalTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();

    [Fact]
    public void Service_WithoutPrice_ShouldKeepPriceNull()
    {
        var service = new Service(
            "Fiyatsız Hizmet",
            price: null,
            durationInMinutes: 30,
            serviceCategoryId: Guid.NewGuid(),
            businessId: BusinessId);

        Assert.Null(service.Price);
        Assert.Null(service.PriceAmount);
        Assert.Null(service.PriceCurrency);
    }

    [Fact]
    public void Service_WithPrice_ShouldExposeMoney()
    {
        var service = new Service(
            "Fiyatlı Hizmet",
            new Money(150m, "TRY"),
            durationInMinutes: 30,
            serviceCategoryId: Guid.NewGuid(),
            businessId: BusinessId);

        Assert.NotNull(service.Price);
        Assert.Equal(150m, service.Price!.Amount);
        Assert.Equal("TRY", service.Price.Currency);
    }

    [Fact]
    public async Task CreateService_WithoutPrice_ShouldSucceed()
    {
        var (business, category) = NewBusinessAndCategory();
        var serviceRepository = new FakeRepository<Service>();

        var sut = new CreateServiceCommandHandler(
            serviceRepository,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<ServiceCategory>(new[] { category }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var result = await sut.Handle(new CreateServiceCommand
        {
            Name = "Fiyatsız Hizmet",
            BusinessId = business.Id,
            ServiceCategoryId = category.Id,
            DurationInMinutes = 30,
            Price = null
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var service = Assert.Single(serviceRepository.Items);
        Assert.Null(service.Price);
    }

    [Fact]
    public async Task CreateService_WithPrice_ShouldStorePrice()
    {
        var (business, category) = NewBusinessAndCategory();
        var serviceRepository = new FakeRepository<Service>();

        var sut = new CreateServiceCommandHandler(
            serviceRepository,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<ServiceCategory>(new[] { category }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var result = await sut.Handle(new CreateServiceCommand
        {
            Name = "Fiyatlı Hizmet",
            BusinessId = business.Id,
            ServiceCategoryId = category.Id,
            DurationInMinutes = 30,
            Price = 200m,
            Currency = "TRY"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var service = Assert.Single(serviceRepository.Items);
        Assert.NotNull(service.Price);
        Assert.Equal(200m, service.Price!.Amount);
    }

    [Fact]
    public void CreateServiceValidator_ShouldAllowMissingPrice_ButRejectZero()
    {
        var validator = new CreateServiceCommandValidator();

        var withoutPrice = validator.Validate(new CreateServiceCommand
        {
            Name = "Fiyatsız Hizmet",
            BusinessId = BusinessId,
            OwnerId = OwnerId,
            ServiceCategoryId = Guid.NewGuid(),
            DurationInMinutes = 30,
            Price = null
        });

        Assert.True(withoutPrice.IsValid);

        var withZero = validator.Validate(new CreateServiceCommand
        {
            Name = "Sıfır Fiyatlı Hizmet",
            BusinessId = BusinessId,
            OwnerId = OwnerId,
            ServiceCategoryId = Guid.NewGuid(),
            DurationInMinutes = 30,
            Price = 0m
        });

        Assert.False(withZero.IsValid);
        Assert.Contains(withZero.Errors, e => e.PropertyName == nameof(CreateServiceCommand.Price));
    }

    [Fact]
    public async Task UpdateService_WithoutPrice_ShouldClearExistingPrice()
    {
        var (business, category) = NewBusinessAndCategory();
        var service = new Service(
            "Mevcut Hizmet",
            new Money(100m),
            30,
            category.Id,
            business.Id);
        var serviceRepository = new FakeRepository<Service>(new[] { service });

        var sut = new UpdateServiceCommandHandler(
            serviceRepository,
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<ServiceCategory>(new[] { category }),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId));

        var result = await sut.Handle(new UpdateServiceCommand
        {
            ServiceId = service.Id,
            BusinessId = business.Id,
            OwnerId = OwnerId,
            Name = service.Name,
            ServiceCategoryId = category.Id,
            DurationInMinutes = 30,
            Price = null
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(service.Price);
    }

    [Fact]
    public async Task GetServicesByBusiness_ShouldExcludeUnpricedServices()
    {
        var priced = new Service("Fiyatlı", new Money(100m), 30, Guid.NewGuid(), BusinessId);
        var unpriced = new Service("Fiyatsız", null, 30, Guid.NewGuid(), BusinessId);

        var sut = new GetServicesByBusinessQueryHandler(
            new FakeRepository<Service>(new[] { priced, unpriced }));

        var result = await sut.Handle(new GetServicesByBusinessQuery
        {
            BusinessId = BusinessId,
            PageNumber = 1,
            PageSize = 10
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(priced.Id, dto.Id);
    }

    [Fact]
    public async Task SearchServices_ShouldExcludeUnpricedServices()
    {
        var priced = new Service("Fiyatlı", new Money(100m), 30, Guid.NewGuid(), BusinessId);
        var unpriced = new Service("Fiyatsız", null, 30, Guid.NewGuid(), BusinessId);

        var sut = new SearchServicesQueryHandler(
            new FakeRepository<Service>(new[] { priced, unpriced }));

        var result = await sut.Handle(new SearchServicesQuery
        {
            BusinessId = BusinessId,
            PageNumber = 1,
            PageSize = 20
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(priced.Id, dto.Id);
    }

    private static (Business Business, ServiceCategory Category) NewBusinessAndCategory()
    {
        var business = TestData.NewBusiness(OwnerId);
        var category = new ServiceCategory(Guid.NewGuid(), 1);
        business.AddServiceCategory(category);
        return (business, category);
    }
}
