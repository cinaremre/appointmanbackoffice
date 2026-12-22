using System.Data;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Features.Businesses.Commands.CreateBusiness;
using Rezervise.Application.Features.Businesses.Queries.GetBusinessById;
using Rezervise.Application.Features.Businesses.Queries.GetPublicBusinessBySlug;
using Rezervise.Application.Features.Owner.Businesses.Queries.GetMyBusinessDetail;
using Rezervise.Domain.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Rezervise.Tests.Application;

/// <summary>
/// Isletme slug normalizasyonu, benzersizlestirme, ayrilmis rotalar,
/// isim degisikliginde slug kararliligi ve public slug uclari.
/// </summary>
public class BusinessSlugTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid ServiceId = Guid.NewGuid();

    [Theory]
    [InlineData("Deniz Erkek Kuaförü", "deniz-erkek-kuaforu")]
    [InlineData("ÇİĞDEM ÖZTÜRK ŞAHİN IŞIK", "cigdem-ozturk-sahin-isik")]
    [InlineData("  Deniz   Erkek -- Kuaförü!  ", "deniz-erkek-kuaforu")]
    [InlineData("Café & Bar (Kadıköy)", "cafe-bar-kadikoy")]
    [InlineData("!!!", "isletme")]
    [InlineData("", "isletme")]
    [InlineData("123-456", "123-456")]
    public void Normalize_ShouldApplyTurkishAndSlugRules(string input, string expected)
    {
        Assert.Equal(expected, BusinessSlug.Normalize(input));
    }

    [Fact]
    public void Normalize_ShouldLimitLength_AndNotEndWithHyphen()
    {
        var input = new string('a', 100) + " " + new string('b', 20);

        var slug = BusinessSlug.Normalize(input);

        Assert.True(slug.Length <= BusinessSlug.MaxLength);
        Assert.False(slug.EndsWith('-'));
        Assert.DoesNotContain("--", slug);
    }

    [Fact]
    public void GenerateUnique_ShouldAppendIncrementingSuffixes_ForCollisions()
    {
        var taken = new[] { "deniz-erkek-kuaforu" };

        Assert.Equal("deniz-erkek-kuaforu-2",
            BusinessSlug.GenerateUnique("Deniz Erkek Kuaförü", taken));

        Assert.Equal("deniz-erkek-kuaforu-3",
            BusinessSlug.GenerateUnique("Deniz Erkek Kuaförü",
                new[] { "deniz-erkek-kuaforu", "deniz-erkek-kuaforu-2" }));
    }

    [Theory]
    [InlineData("Admin", "admin-2")]
    [InlineData("api", "api-2")]
    [InlineData("Support", "support-2")]
    [InlineData("Dashboard", "dashboard-2")]
    public void GenerateUnique_ShouldAvoidReservedRoutes(string name, string expected)
    {
        Assert.Equal(expected, BusinessSlug.GenerateUnique(name, Array.Empty<string>()));
        Assert.Equal(expected, BusinessSlug.GenerateUnique(name, null));
    }

    [Fact]
    public void GenerateUnique_ShouldKeepLengthLimit_WhenAddingSuffix()
    {
        var name = new string('a', 120);

        var slug = BusinessSlug.GenerateUnique(name, new[] { new string('a', BusinessSlug.MaxLength) });

        Assert.True(slug.Length <= BusinessSlug.MaxLength);
        Assert.EndsWith("-2", slug);
    }

    [Fact]
    public void BusinessRename_ShouldNotChangeSlug()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        business.SetSlug("deniz-erkek-kuaforu");

        business.SetName("Tamamen Farkli Bir Ad");

        Assert.Equal("deniz-erkek-kuaforu", business.Slug);
    }

    [Fact]
    public async Task CreateBusiness_ShouldGenerateTurkishNormalizedSlug_AndResolveCollisions()
    {
        var owner = TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);
        var repo = new FakeRepository<Business>();

        CreateBusinessCommandHandler CreateHandler() => new(
            repo,
            new FakeRepository<User>(new[] { owner }),
            new FakeRepository<BusinessCategory>(),
            new FakeUnitOfWork(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var first = await CreateHandler().Handle(NewCreateCommand("Deniz Erkek Kuaförü"), CancellationToken.None);
        var second = await CreateHandler().Handle(NewCreateCommand("Deniz Erkek Kuaforu"), CancellationToken.None);
        var reserved = await CreateHandler().Handle(NewCreateCommand("Support"), CancellationToken.None);

        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(second.IsSuccess, second.Error?.Message);
        Assert.True(reserved.IsSuccess, reserved.Error?.Message);

        var firstBusiness = repo.Items.Single(b => b.Id == first.Value);
        var secondBusiness = repo.Items.Single(b => b.Id == second.Value);
        var reservedBusiness = repo.Items.Single(b => b.Id == reserved.Value);

        Assert.Equal("deniz-erkek-kuaforu", firstBusiness.Slug);
        Assert.Equal("deniz-erkek-kuaforu-2", secondBusiness.Slug);
        Assert.Equal("support-2", reservedBusiness.Slug);
    }

    [Fact]
    public async Task CreateBusiness_ShouldRetryWithNextSlug_WhenUniqueIndexConflictOccurs()
    {
        var owner = TestData.NewUser(OwnerId, EnumUserRole.BusinessOwner);
        var repo = new FakeRepository<Business>();
        var unitOfWork = new ConflictOnceUnitOfWork();

        var handler = new CreateBusinessCommandHandler(
            repo,
            new FakeRepository<User>(new[] { owner }),
            new FakeRepository<BusinessCategory>(),
            unitOfWork,
            TestCurrentUserService.For(OwnerId, "BusinessOwner"));

        var result = await handler.Handle(NewCreateCommand("Deniz Erkek Kuaförü"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(2, unitOfWork.Attempts);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
        var created = repo.Items.Single(b => b.Id == result.Value);
        Assert.Equal("deniz-erkek-kuaforu-2", created.Slug);
    }

    [Fact]
    public void PublicUrlOptions_ShouldReadBaseUrlFromConfiguration_AndBuildFullUrl()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PublicUrl:BaseUrl"] = "https://app.example.test/"
            })
            .Build();

        var options = PublicUrlOptions.FromConfiguration(configuration);

        Assert.Equal("https://app.example.test", options.BaseUrl);
        Assert.Equal("https://app.example.test/deniz-erkek-kuaforu",
            options.BuildUrl("deniz-erkek-kuaforu"));
    }

    [Fact]
    public async Task GetBusinessById_AndOwnerDetail_ShouldReturnSlugAndConfiguredPublicUrl()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        business.SetSlug("deniz-erkek-kuaforu");
        var options = new PublicUrlOptions { BaseUrl = "https://rezervise.example" };

        var detailHandler = new GetBusinessByIdQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<City>(),
            new FakeRepository<District>(),
            options);

        var detail = await detailHandler.Handle(
            new GetBusinessByIdQuery { BusinessId = BusinessId }, CancellationToken.None);

        Assert.True(detail.IsSuccess, detail.Error?.Message);
        Assert.Equal("deniz-erkek-kuaforu", detail.Value!.Slug);
        Assert.Equal("https://rezervise.example/deniz-erkek-kuaforu", detail.Value.PublicUrl);

        var ownerHandler = new GetMyBusinessDetailQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Employee>(),
            new FakeRepository<Service>(),
            new FakeRepository<Appointment>(),
            new FakeRepository<City>(),
            TestCurrentUserService.For(OwnerId, "BusinessOwner"),
            options);

        var ownerDetail = await ownerHandler.Handle(
            new GetMyBusinessDetailQuery { BusinessId = BusinessId }, CancellationToken.None);

        Assert.True(ownerDetail.IsSuccess, ownerDetail.Error?.Message);
        Assert.Equal("deniz-erkek-kuaforu", ownerDetail.Value!.Slug);
        Assert.Equal("https://rezervise.example/deniz-erkek-kuaforu", ownerDetail.Value.PublicUrl);
    }

    [Fact]
    public async Task GetPublicBusinessBySlug_ShouldReturnPublicBusinessAndActiveServices()
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId);
        business.SetSlug("deniz-erkek-kuaforu");
        var activeService = TestData.NewService(BusinessId, ServiceId, 45);
        var deletedService = TestData.NewService(BusinessId, Guid.NewGuid(), 30);
        deletedService.SoftDelete();

        var handler = new GetPublicBusinessBySlugQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Service>(new[] { activeService, deletedService }),
            new PublicUrlOptions { BaseUrl = "https://rezervise.com" });

        var result = await handler.Handle(
            new GetPublicBusinessBySlugQuery { Slug = "  DENIZ-ERKEK-KUAFORU " },
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(BusinessId, result.Value!.Id);
        Assert.Equal(business.Name, result.Value.BusinessName);
        Assert.Equal("deniz-erkek-kuaforu", result.Value.Slug);
        Assert.Equal("https://rezervise.com/deniz-erkek-kuaforu", result.Value.PublicUrl);
        var service = Assert.Single(result.Value.Services);
        Assert.Equal(ServiceId, service.Id);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public async Task GetPublicBusinessBySlug_ShouldReturnNotFound_WhenBusinessNotPublic(
        bool isActive, bool isApproved, bool isDeleted)
    {
        var business = TestData.NewBusiness(OwnerId, BusinessId, approved: false);
        business.SetSlug("deniz-erkek-kuaforu");
        if (isApproved)
            business.Approve();
        if (!isActive)
            business.Deactivate("Test");
        if (!isDeleted)
        {
            // Silinmemis birak.
        }
        else
        {
            business.SoftDelete();
        }

        var handler = new GetPublicBusinessBySlugQueryHandler(
            new FakeRepository<Business>(new[] { business }),
            new FakeRepository<Service>());

        var result = await handler.Handle(
            new GetPublicBusinessBySlugQuery { Slug = "deniz-erkek-kuaforu" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NOT_FOUND", result.Error!.Code);
    }

    [Fact]
    public async Task GetPublicBusinessBySlug_ShouldReturnNotFound_WhenSlugMissing()
    {
        var handler = new GetPublicBusinessBySlugQueryHandler(
            new FakeRepository<Business>(),
            new FakeRepository<Service>());

        var result = await handler.Handle(
            new GetPublicBusinessBySlugQuery { Slug = "yok-boyle-isletme" },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NOT_FOUND", result.Error!.Code);
    }

    private static CreateBusinessCommand NewCreateCommand(string name) => new()
    {
        Name = name,
        BusinessType = EnumBusinessType.Hairdresser,
        Address = new Address(34, null, "Test Sokak", "34000"),
        PhoneNumber = new PhoneNumber("+905550000000"),
        Email = new Email($"owner-{Guid.NewGuid():N}@test.com"),
        OwnerId = OwnerId
    };

    /// <summary>
    /// Ilk kayitta slug unique index ihlali firlatan, ikinci denemede basarili
    /// olan test unit of work'u. Es zamanli olusturma cakismasini simule eder.
    /// </summary>
    private sealed class ConflictOnceUnitOfWork : IUnitOfWork
    {
        private readonly FakeUnitOfWork _inner = new();

        public int SaveChangesCount => _inner.SaveCount;
        public int Attempts { get; private set; }

        public IRepository<T> Repository<T>() where T : class, IAggregateRoot => _inner.Repository<T>();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Attempts++;
            if (Attempts == 1)
            {
                throw new DuplicateKeyException("Business", "Bu işletme web adresi zaten kullanılıyor.", "UX_Businesses_Slug");
            }

            return _inner.SaveChangesAsync(cancellationToken);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => _inner.BeginTransactionAsync(cancellationToken);
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => _inner.CommitTransactionAsync(cancellationToken);
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => _inner.RollbackTransactionAsync(cancellationToken);
        public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default)
            => _inner.ExecuteInTransactionAsync(operation, isolationLevel, cancellationToken);
        public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken cancellationToken = default)
            => _inner.ExecuteInTransactionAsync(operation, isolationLevel, cancellationToken);
        public void Dispose() => _inner.Dispose();
    }
}
