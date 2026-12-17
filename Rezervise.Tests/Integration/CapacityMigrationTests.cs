using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Rezervise.Infrastructure.Persistence.Context;
using Rezervise.Infrastructure.Persistence.SeedData;

namespace Rezervise.Tests.Integration;

public sealed class CapacityMigrationTests
{
    [Fact]
    public async Task EmptyLocalDatabase_MigratesAndSeedsTwice()
    {
        var name = $"Rezervise_Test_Capacity_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer($@"Server=(localdb)\mssqllocaldb;Database={name};Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;
        await using var db = new AppDbContext(options);
        try
        {
            for (var i = 0; i < 2; i++)
            {
                await db.Database.MigrateAsync();
                await SubscriptionSeed.SeedAsync(db, NullLogger.Instance);
                db.ChangeTracker.Clear();
                Assert.Equal(27, await db.FeatureDefinitions.CountAsync());
                Assert.Equal(34, await db.FeaturePrices.CountAsync());
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());
                var facts = new Rezervise.Infrastructure.Services.ReportFacts(db);
                var start = DateTime.UtcNow.AddDays(-30);
                var id = Guid.NewGuid();
                var customers = await facts.Customers(id,start,DateTime.UtcNow,default);
                Assert.Equal(0,customers.Returning);
                Assert.Empty(await facts.Margins(id,start,DateTime.UtcNow,default));
                var active = db.Model.FindEntityType(typeof(Rezervise.Domain.Entities.Appointment))!.GetIndexes()
                    .Single(x => x.GetDatabaseName()=="UX_Appointments_EmployeeId_AppointmentDate_Active");
                Assert.Contains("IsGroupSession",active.GetFilter());
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
