using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Capacity;
using Rezervise.Domain.Enums;

namespace Rezervise.Api.Shared;

[ApiController]
[Authorize]
#if BACKOFFICE_API
[Route("api/v1/owner/capacity")]
#else
[Route("api")]
[Route("api/v2")]
#endif
public sealed class CapacityController(ISender mediator) : ControllerBase
{
    /// <summary>İşletmenin davetlerini listeler.</summary>
    [HttpGet("referrals"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> ListReferrals(Guid businessId, CancellationToken ct) => Dispatch(new Referrals(businessId), ct);

    /// <summary>Ödül tahakkuk ettirmeden daveti kaydeder.</summary>
    [HttpPost("referrals"), ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> AddReferral(Guid businessId, [FromBody] ReferralInput input, CancellationToken ct) => Dispatch(new Referrals(businessId, input), ct);

    /// <summary>Yeniden randevu öneri ayarlarını listeler.</summary>
    [HttpGet("recurring-series/settings"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> GetRebooking(Guid businessId, CancellationToken ct) => Dispatch(new RebookRequest(businessId), ct);

    /// <summary>Yeniden randevu öneri ayarlarını değiştirir.</summary>
    [HttpPut("recurring-series/settings"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> SetRebooking(Guid businessId, [FromBody] RebookingSettings input, CancellationToken ct)
        => Dispatch(new RebookRequest(businessId, Settings: input), ct);

    /// <summary>Tamamlanan randevu için süreli öneri oluşturur.</summary>
    [HttpPost("appointments/{id:guid}/rebook-proposal"), ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Propose(Guid businessId, Guid id, CancellationToken ct) => Dispatch(new RebookRequest(businessId, id), ct);

    /// <summary>Randevu önerisini müşteri adına kabul eder.</summary>
    [HttpPost("rebook-proposals/{id:guid}/accept"), ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> AcceptRebooking(Guid id, CancellationToken ct) => Dispatch(new AcceptProposal(id), ct);

    /// <summary>Etkin aboneliğin tekrar ücretlendirilmeden satın alabileceği paketleri listeler.</summary>
    [HttpGet("offers")]
    [ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> AvailableOffers(Guid businessId, CancellationToken ct)
        => Dispatch(new Offers(businessId), ct);

    [HttpPost("offers/trials/{code}")]
    [ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> StartTrial(Guid businessId, string code, CancellationToken ct)
        => Dispatch(new Offers(businessId, Trial: code), ct);

    [HttpPost("offers/packages/{code}")]
    [ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> BuyPackage(Guid businessId, string code, [FromBody] BundleOrder order,
        [FromHeader(Name = "Idempotency-Key")] string key, CancellationToken ct)
        => Dispatch(new Offers(businessId, Bundle: code, Order: order, Key: key), ct);

    public record TextBody(string Text);
    public record ChannelBody(string Channel);
    public record TokenBody(string Token);

    private async Task<IActionResult> Dispatch(IRequest<Result<object>> request, CancellationToken ct)
    {
        var result = await mediator.Send(request, ct);
        if (result.IsSuccess)
        {
#if BACKOFFICE_API
            return Ok(new { Data=result.Value });
#else
            return Ok(result);
#endif
        }
        var status = result.Error!.Code switch
        {
            "FEATURE_NOT_ENABLED" or "FORBIDDEN" => 403,
            "FEATURE_QUOTA_EXCEEDED" or "CONFLICT" => 409,
            "NOT_FOUND" => 404,
            "TOO_MANY_REQUESTS" => 429,
            "UNAUTHORIZED" => 401,
            "INTERNAL_ERROR" => 500,
            _ => 400
        };
        return StatusCode(status, new { result.Error, result.Error.Code, Title = result.Error.Message, Status = status });
    }

    /// <summary>Fiyat kurallarını listeler.</summary>
    [HttpGet("pricing/rules")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Rules(Guid businessId, CancellationToken ct)
        => Dispatch(new PricingRules(businessId), ct);

    /// <summary>Yeni fiyat kuralı ekler.</summary>
    [HttpPost("pricing/rules")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> AddRule(Guid businessId, [FromBody] PriceInput input, CancellationToken ct)
        => Dispatch(new PricingRules(businessId, Input: input), ct);

    /// <summary>Kuralın yeni sürümünü oluşturur.</summary>
    [HttpPut("pricing/rules/{id:guid}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> EditRule(Guid businessId, Guid id, [FromBody] PriceInput input, CancellationToken ct)
        => Dispatch(new PricingRules(businessId, id, input), ct);

    /// <summary>Fiyat kuralını kaldırır.</summary>
    [HttpDelete("pricing/rules/{id:guid}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> RemoveRule(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new PricingRules(businessId, id), ct);

    /// <summary>Seçilen saat için indirim dahil fiyatı gösterir.</summary>
    [AllowAnonymous]
    [HttpGet("pricing/quote")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Price(Guid businessId, Guid serviceId, Guid employeeId, DateTime date, CancellationToken ct)
        => Dispatch(new Quote(businessId, serviceId, employeeId, date), ct);

    /// <summary>Kaynakları ve günün rezervasyonlarını listeler.</summary>
    [HttpGet("resources")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Resources(Guid businessId, DateTime? date, CancellationToken ct)
        => Dispatch(new ResourcesRequest(businessId, Date: date), ct);

    /// <summary>Günlük kaynak doluluğunu gösterir.</summary>
    [HttpGet("resources/availability")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Availability(Guid businessId, DateTime date, CancellationToken ct)
        => Dispatch(new ResourcesRequest(businessId, Date: date), ct);

    /// <summary>Kaynak ve hizmet gereksinimi ekler.</summary>
    [HttpPost("resources")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> CreateResource(Guid businessId, [FromBody] ResourceInput input, CancellationToken ct)
        => Dispatch(new ResourcesRequest(businessId, Input: input), ct);

    /// <summary>Kaynak kapasitesini günceller.</summary>
    [HttpPut("resources/{id:guid}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> EditResource(Guid businessId, Guid id, [FromBody] ResourceInput input, CancellationToken ct)
        => Dispatch(new ResourcesRequest(businessId, id, input), ct);

    /// <summary>Kaynağı kaldırır.</summary>
    [HttpDelete("resources/{id:guid}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> DeleteResource(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new ResourcesRequest(businessId, id), ct);

    /// <summary>Hizmetin grup kapasitesini belirler.</summary>
    [HttpPut("services/{id:guid}/group-capacity")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> GroupSize(Guid businessId, Guid id, [FromBody] int capacity, CancellationToken ct)
        => Dispatch(new GroupLimit(businessId, id, capacity), ct);

    /// <summary>Sırayı ve ortalama beklemeyi listeler.</summary>
    [HttpGet("walkin/queue")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Queue(Guid businessId, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId), ct);

    /// <summary>Sıraya ekler.</summary>
    [HttpPost("walkin/entries")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Join(Guid businessId, [FromBody] WalkInInput input, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId, Input: input), ct);

    /// <summary>Sıra durumunu değiştirir.</summary>
    [HttpPost("walkin/{id:guid}/book")]
    [ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> BookWalkIn(Guid businessId, Guid id, [FromBody] WalkInBooking input, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId, id, "book", Booking: input), ct);

    [HttpPost("walkin/{id:guid}/call")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Queuecall(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId, id, "call"), ct);

    /// <summary>Sıra durumunu değiştirir.</summary>
    [HttpPost("walkin/{id:guid}/complete")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Queuecomplete(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId, id, "complete"), ct);

    /// <summary>Sıra durumunu değiştirir.</summary>
    [HttpPost("walkin/{id:guid}/cancel")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Queuecancel(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new QueueRequest(businessId, id, "cancel"), ct);

    /// <summary>Randevu serilerini listeler.</summary>
    [HttpGet("recurring-series")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Series(Guid businessId, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId), ct);

    /// <summary>En fazla on iki randevu oluşturur ve atlananları döndürür.</summary>
    [HttpPost("recurring-series")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> CreateSeries(Guid businessId, [FromBody] SeriesInput input, [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, Input: input, Key: key), ct);

    /// <summary>Seri durumunu değiştirir.</summary>
    [HttpPut("recurring-series/{id:guid}")]
    [ProducesResponseType(200), ProducesResponseType(403), ProducesResponseType(409)]
    public Task<IActionResult> MoveSeriesAppointments(Guid businessId, Guid id, [FromBody] MoveSeries input, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, id, Move: input), ct);

    [HttpPost("recurring-series/{id:guid}/pause")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Seriespause(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, id, "pause"), ct);

    /// <summary>Seri durumunu değiştirir.</summary>
    [HttpPost("recurring-series/{id:guid}/resume")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Seriesresume(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, id, "resume"), ct);

    /// <summary>Seri durumunu değiştirir.</summary>
    [HttpPost("recurring-series/{id:guid}/cancel")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Seriescancel(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, id, "cancel"), ct);

    /// <summary>Gelecek randevuları iptal eder.</summary>
    [HttpDelete("recurring-series/{id:guid}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> RemoveSeries(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new SeriesRequest(businessId, id, "cancel"), ct);

    [HttpGet("policy/blacklist")]
    public Task<IActionResult> BlacklistReview(Guid businessId, CancellationToken ct)
        => Dispatch(new ReviewBlacklist(businessId), ct);

    [HttpPost("policy/blacklist/{id:guid}/remove")]
    public Task<IActionResult> BlacklistRemove(Guid businessId, Guid id, [FromBody] TextBody reason, CancellationToken ct)
        => Dispatch(new ReviewBlacklist(businessId, id, reason.Text), ct);

    /// <summary>Randevu politikasını getirir.</summary>
    [HttpGet("businesses/{businessId:guid}/appointment-policy")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Policy(Guid businessId, CancellationToken ct)
        => Dispatch(new PolicyRequest(businessId), ct);

    /// <summary>Randevu politikasını kaydeder.</summary>
    [HttpPut("businesses/{businessId:guid}/appointment-policy")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> SetPolicy(Guid businessId, [FromBody] AppointmentPolicyInput input, CancellationToken ct)
        => Dispatch(new PolicyRequest(businessId, input), ct);

    /// <summary>Müşterinin işletmedeki güvenilirliğini gösterir.</summary>
    [HttpGet("customers/{userId:guid}/reliability")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reliability(Guid businessId, Guid userId, CancellationToken ct)
        => Dispatch(new ReliabilityRequest(businessId, userId, null), ct);

    /// <summary>Misafir geçmişini telefonla sorgular.</summary>
    [HttpGet("customers/lookup")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Lookup(Guid businessId, string phone, CancellationToken ct)
        => Dispatch(new ReliabilityRequest(businessId, null, phone), ct);

    /// <summary>İşletme içi taslak satış açar.</summary>
    [HttpPost("appointments/{id:guid}/draft-sale")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Sale(Guid businessId, Guid id, CancellationToken ct)
        => Dispatch(new DraftSale(businessId, id), ct);

    /// <summary>İşletme yorum yanıtı.</summary>
    [AllowAnonymous]
    [HttpGet("reviews/{id:guid}/reply")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> GetReply(Guid id, CancellationToken ct)
        => Dispatch(new ReplyRequest(id, "read", null), ct);

    /// <summary>İşletme yorum yanıtı.</summary>
    [HttpPost("reviews/{id:guid}/reply")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> PostReply(Guid id, [FromBody] TextBody body, CancellationToken ct)
        => Dispatch(new ReplyRequest(id, "create", body.Text), ct);

    /// <summary>İşletme yorum yanıtı.</summary>
    [HttpPut("reviews/{id:guid}/reply")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> PutReply(Guid id, [FromBody] TextBody body, CancellationToken ct)
        => Dispatch(new ReplyRequest(id, "edit", body.Text), ct);

    /// <summary>İşletme yorum yanıtı.</summary>
    [HttpDelete("reviews/{id:guid}/reply")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> DeleteReply(Guid id, CancellationToken ct)
        => Dispatch(new ReplyRequest(id, "delete", null), ct);

    /// <summary>Bekleme listesini görüntüler.</summary>
    [HttpGet("waitlist/entries")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Waitlistentries(Guid businessId, EnumWaitlistEntryStatus? status, CancellationToken ct)
        => Dispatch(new WaitlistQuery(businessId, "entries", Status: status), ct);

    /// <summary>Bekleme listesini görüntüler.</summary>
    [HttpGet("waitlist/offers")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Waitlistoffers(Guid businessId, CancellationToken ct)
        => Dispatch(new WaitlistQuery(businessId, "offers"), ct);

    /// <summary>Bekleme listesini görüntüler.</summary>
    [HttpGet("waitlist/settings")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Waitlistsettings(Guid businessId, CancellationToken ct)
        => Dispatch(new WaitlistQuery(businessId, "settings"), ct);

    /// <summary>Otomatik teklif ayarlarını değiştirir.</summary>
    [HttpPut("waitlist/settings")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> SetWaitlist(Guid businessId, [FromBody] WaitlistSettings input, CancellationToken ct)
        => Dispatch(new WaitlistQuery(businessId, "settings", input), ct);

    /// <summary>Müşteri kendisine gelen teklifi reddeder.</summary>
    [HttpPost("waitlist/offers/{id:guid}/decline")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> DeclineOffer(Guid id, CancellationToken ct)
        => Dispatch(new DeclineOffer(id), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/openings")]
    [ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Openings(Guid businessId, CancellationToken ct, int offset = 0)
        => Dispatch(new CapacityOverview(businessId, offset), ct);

    [HttpGet("reports/margins")]
    [ProducesResponseType(200), ProducesResponseType(403)]
    public Task<IActionResult> Margins(Guid businessId, DateTime? from, DateTime? to, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "margins", from, to, "service", 14), ct);

    [HttpGet("reports/occupancy")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportoccupancy(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "occupancy", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/no-show")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportnoshow(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "no-show", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/revenue")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportrevenue(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "revenue", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/heatmap")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportheatmap(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "heatmap", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/channels")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportchannels(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "channels", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Kapasite ve performans özeti.</summary>
    [HttpGet("reports/forecast")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Reportforecast(Guid businessId, DateTime? from, DateTime? to, string? groupBy, int? days, CancellationToken ct)
        => Dispatch(new CapacityReport(businessId, "forecast", from, to, groupBy ?? "day", days ?? 14), ct);

    /// <summary>Mesajlaşma bilgilerini getirir.</summary>
    [HttpGet("messaging/settings")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Messagingsettings(Guid businessId, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "settings"), ct);

    /// <summary>Mesajlaşma bilgilerini getirir.</summary>
    [HttpGet("messaging/templates")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Messagingtemplates(Guid businessId, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "templates"), ct);

    /// <summary>Mesajlaşma bilgilerini getirir.</summary>
    [HttpGet("messaging/logs")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Messaginglogs(Guid businessId, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "logs"), ct);

    /// <summary>Hatırlatma kanallarını ayarlar.</summary>
    [HttpPut("messaging/settings")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> SetMessaging(Guid businessId, [FromBody] MessageSettings input, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "settings", input), ct);

    /// <summary>Kanal şablonunu kaydeder.</summary>
    [HttpPost("messaging/templates")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> SetTemplate(Guid businessId, [FromBody] TemplateInput input, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "templates", Template: input), ct);

    /// <summary>İşletme sahibine test mesajı gönderir.</summary>
    [HttpPost("messaging/test-send")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Messagingtestsend(Guid businessId, [FromBody] ChannelBody body, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "test-send", Channel: body.Channel), ct);

    /// <summary>Kendi kanal iznini geri alır.</summary>
    [HttpPost("messaging/stop")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Messagingstop(Guid businessId, [FromBody] ChannelBody body, CancellationToken ct)
        => Dispatch(new MessagingRequest(businessId, "stop", Channel: body.Channel), ct);

    /// <summary>Tek kullanımlık bağlantı ile randevuyu yanıtlar.</summary>
    [AllowAnonymous]
    [HttpPost("appointments/{id:guid}/confirm")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Appointmentconfirm(Guid id, [FromBody] TokenBody body, CancellationToken ct)
        => Dispatch(new RespondToAppointment(id, body.Token, true), ct);

    /// <summary>Tek kullanımlık bağlantı ile randevuyu yanıtlar.</summary>
    [AllowAnonymous]
    [HttpPost("appointments/{id:guid}/decline")]
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    public Task<IActionResult> Appointmentdecline(Guid id, [FromBody] TokenBody body, CancellationToken ct)
        => Dispatch(new RespondToAppointment(id, body.Token, false), ct);

#if !BACKOFFICE_API
    /// <summary>Bağlantı tarayıcıları randevuyu değiştirmesin diye yalnızca form gösterir.</summary>
    [AllowAnonymous, HttpGet("/confirm/{token}"), HttpGet("/cancel/{token}"), HttpGet("/rebook/{token}")]
    [ProducesResponseType(200)]
    public IActionResult Landing(string token)
    {
        if (token.Length != 64 || !token.All(Uri.IsHexDigit)) return BadRequest();
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; form-action 'self'; frame-ancestors 'none'";
        var title = Request.Path.StartsWithSegments("/rebook") ? "Önerilen randevuyu kabul et" : Request.Path.StartsWithSegments("/confirm") ? "Randevumu teyit et" : "Randevumu iptal et";
        return Content($"<!doctype html><html lang='tr'><meta charset='utf-8'><title>{title}</title><form method='post'><button>{title}</button></form></html>", "text/html");
    }

    /// <summary>Teyit veya iptal formunu işler.</summary>
    [AllowAnonymous, HttpPost("/confirm/{token}"), HttpPost("/cancel/{token}"), HttpPost("/rebook/{token}")]
    [ProducesResponseType(200)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Respond(string token, CancellationToken ct)
    {
        var result = Request.Path.StartsWithSegments("/rebook") ? await mediator.Send(new AcceptProposal(Guid.Empty, token), ct)
            : await mediator.Send(new RespondToAppointment(null, token, Request.Path.StartsWithSegments("/confirm")), ct);
        return result.IsSuccess ? Content("Yanıtınız kaydedildi.") : StatusCode(409, "Bu bağlantı artık geçerli değil.");
    }
#endif
}
