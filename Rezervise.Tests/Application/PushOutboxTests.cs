using Rezervise.Application.Common.Diagnostics;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Services;
using Rezervise.Application.Features.Users.Commands.RegisterUser;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using Rezervise.Infrastructure.Services.Sms;
using Rezervise.Tests.Fakes;

namespace Rezervise.Tests.Application;

/// <summary>
/// Kalıcı push kuyruğu: kuyruğa yazma, gönderim sonuçlarının kaydı, yeniden
/// deneme ve dead-letter, geçersiz token temizliği, kira kilidi ve üyelikte
/// FCM cihaz kaydı.
/// </summary>
public class PushOutboxTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly string Token = "fcm-" + new string('x', 60);

    [Fact]
    public async Task Enqueue_ShouldPersistPendingRow_WithSerializedData()
    {
        var outbox = new FakeRepository<PushNotification>();
        var unitOfWork = new FakeUnitOfWork();
        var queue = new PushOutboxQueue(outbox, unitOfWork, new StubDateTimeService(Now));

        var accepted = await queue.EnqueueAsync(new PushMessage
        {
            UserId = UserId,
            Token = Token,
            Title = "Randevu",
            Body = "Teyit bekleniyor",
            Data = new Dictionary<string, string> { ["type"] = "appointment" }
        }, CancellationToken.None);

        Assert.True(accepted);
        var row = Assert.Single(outbox.Items);
        Assert.Equal(PushNotification.StatusPending, row.Status);
        Assert.Equal(Token, row.Token);
        Assert.Equal(Now, row.NextAttemptAtUtc);
        Assert.Contains("appointment", row.DataJson);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Enqueue_ShouldReturnFalse_ForInvalidMessage()
    {
        var outbox = new FakeRepository<PushNotification>();
        var queue = new PushOutboxQueue(outbox, new FakeUnitOfWork(), new StubDateTimeService(Now));

        var accepted = await queue.EnqueueAsync(new PushMessage
        {
            UserId = UserId,
            Token = " ",
            Title = "Başlık"
        }, CancellationToken.None);

        Assert.False(accepted);
        Assert.Empty(outbox.Items);
    }

    [Fact]
    public async Task Dispatch_ShouldMarkSent_AndStoreProviderMessageId()
    {
        var entry = NewEntry();
        var outbox = new FakeRepository<PushNotification>(new[] { entry });
        var sender = new ScriptedSender(PushSendResult.Accepted("projects/x/messages/1"));
        var dispatcher = NewDispatcher(outbox, new FakeRepository<DeviceToken>(), sender, new StubDateTimeService(Now));

        var processed = await dispatcher.DispatchDueAsync(10, CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Equal(PushNotification.StatusSent, entry.Status);
        Assert.Equal("projects/x/messages/1", entry.ProviderMessageId);
        Assert.Equal(1, entry.Attempts);
        Assert.NotNull(entry.SentAtUtc);
        Assert.Null(entry.LockedUntilUtc);
    }

    [Fact]
    public async Task Dispatch_ShouldDeactivateDevice_WhenTokenIsUnregistered()
    {
        var entry = NewEntry();
        var device = new DeviceToken(UserId, Token, EnumDevicePlatform.Android, Now);
        var devices = new FakeRepository<DeviceToken>(new[] { device });
        var dispatcher = NewDispatcher(
            new FakeRepository<PushNotification>(new[] { entry }),
            devices,
            new ScriptedSender(PushSendResult.Unregistered),
            new StubDateTimeService(Now));

        await dispatcher.DispatchDueAsync(10, CancellationToken.None);

        Assert.Equal(PushNotification.StatusInvalidToken, entry.Status);
        Assert.False(device.IsActive);
    }

    [Fact]
    public async Task Dispatch_ShouldRetry_ThenDeadLetter_AfterMaxAttempts()
    {
        var entry = NewEntry();
        var outbox = new FakeRepository<PushNotification>(new[] { entry });
        var clock = new StubDateTimeService(Now);
        var sender = new ScriptedSender(PushSendResult.Failed("FCM_UNAVAILABLE"));
        var dispatcher = NewDispatcher(outbox, new FakeRepository<DeviceToken>(), sender, clock);

        await dispatcher.DispatchDueAsync(10, CancellationToken.None);
        Assert.Equal(PushNotification.StatusRetry, entry.Status);
        Assert.Equal(1, entry.Attempts);
        Assert.True(entry.NextAttemptAtUtc > Now);

        // Henüz zamanı gelmedi: yeniden alınmamalı.
        Assert.Equal(0, await dispatcher.DispatchDueAsync(10, CancellationToken.None));

        clock.UtcNow = entry.NextAttemptAtUtc;
        await dispatcher.DispatchDueAsync(10, CancellationToken.None);
        Assert.Equal(PushNotification.StatusRetry, entry.Status);
        Assert.Equal(2, entry.Attempts);

        clock.UtcNow = entry.NextAttemptAtUtc;
        await dispatcher.DispatchDueAsync(10, CancellationToken.None);

        Assert.Equal(PushNotification.StatusFailed, entry.Status);
        Assert.Equal(PushDispatcher.MaxAttempts, entry.Attempts);
        Assert.Equal("FCM_UNAVAILABLE", entry.LastError);
        Assert.Equal(3, sender.CallCount);
    }

    [Fact]
    public async Task Dispatch_ShouldSkipRows_LockedByAnotherWorker()
    {
        var entry = NewEntry();
        entry.Lock(Now, TimeSpan.FromMinutes(2));
        var sender = new ScriptedSender(PushSendResult.Accepted(null));
        var dispatcher = NewDispatcher(
            new FakeRepository<PushNotification>(new[] { entry }),
            new FakeRepository<DeviceToken>(),
            sender,
            new StubDateTimeService(Now));

        var processed = await dispatcher.DispatchDueAsync(10, CancellationToken.None);

        Assert.Equal(0, processed);
        Assert.Equal(0, sender.CallCount);
        Assert.Equal(PushNotification.StatusPending, entry.Status);
    }

    [Fact]
    public async Task Dispatch_ShouldReclaimRow_WhenLeaseExpired()
    {
        var entry = NewEntry();
        entry.Lock(Now.AddMinutes(-5), TimeSpan.FromMinutes(2));
        var sender = new ScriptedSender(PushSendResult.Accepted(null));
        var dispatcher = NewDispatcher(
            new FakeRepository<PushNotification>(new[] { entry }),
            new FakeRepository<DeviceToken>(),
            sender,
            new StubDateTimeService(Now));

        var processed = await dispatcher.DispatchDueAsync(10, CancellationToken.None);

        Assert.Equal(1, processed);
        Assert.Equal(PushNotification.StatusSent, entry.Status);
    }

    [Fact]
    public async Task Dispatch_ShouldNotSend_SentOrFailedRows()
    {
        var sent = NewEntry();
        sent.MarkSent(null, Now);
        var failed = NewEntry();
        failed.MarkFailed("x", Now);
        var sender = new ScriptedSender(PushSendResult.Accepted(null));
        var dispatcher = NewDispatcher(
            new FakeRepository<PushNotification>(new[] { sent, failed }),
            new FakeRepository<DeviceToken>(),
            sender,
            new StubDateTimeService(Now));

        Assert.Equal(0, await dispatcher.DispatchDueAsync(10, CancellationToken.None));
        Assert.Equal(0, sender.CallCount);
    }

    [Fact]
    public async Task Register_WithFcmToken_ShouldCreateDeviceRecordForNewUser()
    {
        var users = new FakeRepository<User>();
        var devices = new FakeRepository<DeviceToken>();
        var handler = NewRegisterHandler(users, devices);
        var command = NewRegisterCommand();
        command.FcmToken = Token;
        command.FcmPlatform = EnumDevicePlatform.Ios;

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        var device = Assert.Single(devices.Items);
        Assert.Equal(result.Value, device.UserId);
        Assert.Equal(Token, device.Token);
        Assert.Equal(EnumDevicePlatform.Ios, device.Platform);
        Assert.True(device.IsActive);
    }

    [Fact]
    public async Task Register_WithoutFcmToken_ShouldNotCreateDeviceRecord()
    {
        var devices = new FakeRepository<DeviceToken>();
        var handler = NewRegisterHandler(new FakeRepository<User>(), devices);

        var result = await handler.Handle(NewRegisterCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Empty(devices.Items);
    }

    [Fact]
    public async Task Register_WithTokenUsedByAnotherAccount_ShouldDeactivateOldRecord()
    {
        var previousOwner = Guid.NewGuid();
        var previous = new DeviceToken(previousOwner, Token, EnumDevicePlatform.Android, Now);
        var devices = new FakeRepository<DeviceToken>(new[] { previous });
        var handler = NewRegisterHandler(new FakeRepository<User>(), devices);
        var command = NewRegisterCommand();
        command.FcmToken = Token;
        command.FcmPlatform = EnumDevicePlatform.Android;

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.False(previous.IsActive);
        Assert.Equal(2, devices.Items.Count);
        Assert.Single(devices.Items.Where(d => d.IsActive));
    }

    [Fact]
    public void Validator_ShouldRejectTokenWithoutPlatform_AndShortToken()
    {
        var validator = new RegisterUserCommandValidator(new StubLocalizationService());

        var missingPlatform = NewRegisterCommand();
        missingPlatform.FcmToken = Token;
        Assert.False(validator.Validate(missingPlatform).IsValid);

        var shortToken = NewRegisterCommand();
        shortToken.FcmToken = "kisa";
        shortToken.FcmPlatform = EnumDevicePlatform.Android;
        Assert.False(validator.Validate(shortToken).IsValid);

        var valid = NewRegisterCommand();
        valid.FcmToken = Token;
        valid.FcmPlatform = EnumDevicePlatform.Android;
        Assert.True(validator.Validate(valid).IsValid);
    }

    private static PushNotification NewEntry() =>
        new(UserId, Token, "Başlık", "Gövde", null, Now);

    private static PushDispatcher NewDispatcher(
        FakeRepository<PushNotification> outbox,
        FakeRepository<DeviceToken> devices,
        IPushNotificationSender sender,
        IDateTimeService clock) =>
        new(outbox, devices, sender, new FakeUnitOfWork(), clock);

    private static RegisterUserCommandHandler NewRegisterHandler(
        FakeRepository<User> users,
        FakeRepository<DeviceToken> devices)
    {
        var otp = new OtpOptions { FixedCode = "123456", CodeLength = 6, LifetimeMinutes = 5, MaxAttempts = 5, ResendCooldownSeconds = 60 };
        return new RegisterUserCommandHandler(
            users,
            new FakeUnitOfWork(),
            new RezerviseMetrics(),
            new FakeEmailQueue(),
            new EmailOptions { VerificationLinkBaseUrl = "http://localhost/api/Auth/verify-email" },
            new StubLocalizationService(),
            new OtpCodeService(otp),
            new FakeSmsCodeSender(),
            new StubDateTimeService(Now),
            devices);
    }

    private static RegisterUserCommand NewRegisterCommand() => new()
    {
        FirstName = "Test",
        LastName = "Kullanici",
        Email = $"push-{Guid.NewGuid():N}@example.com",
        PhoneNumber = $"+90555{Random.Shared.Next(1000000, 9999999)}",
        Password = "Passw0rd!23",
        Role = EnumUserRole.Customer
    };

    /// <summary>Verilen sonucu döndüren ve çağrı sayısını tutan gönderici.</summary>
    private sealed class ScriptedSender(PushSendResult result) : IPushNotificationSender
    {
        public int CallCount { get; private set; }

        public Task<PushSendResult> SendAsync(PushMessage message, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(result);
        }
    }
}
