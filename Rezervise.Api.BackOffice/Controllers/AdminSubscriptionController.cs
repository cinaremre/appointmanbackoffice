using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Features.Commands.GrantFeatureAddOnByAdmin;
using Rezervise.Application.Features.Admin.Features.Commands.ManageFeatureCatalog;
using Rezervise.Application.Features.Admin.Features.Commands.ManageFeaturePrices;
using Rezervise.Application.Features.Admin.Features.Commands.SavePlanFeatureMatrix;
using Rezervise.Application.Features.Admin.Features.Queries.AdminBusinessAddOns;
using Rezervise.Application.Features.Admin.Features.Queries.AdminFeatureEntitlements;
using Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.AssignSubscriptionByAdmin;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.CreateSubscriptionPlanByAdmin;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.GrantFeatureOverrideByAdmin;
using Rezervise.Application.Features.Admin.Subscriptions.Commands.UpdateSubscriptionPlanByAdmin;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetAdminFeatureDefinitions;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetAdminSubscriptionPlans;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetBusinessFeatureOverrides;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetBusinessFeatureUsage;
using Rezervise.Application.Features.Admin.Subscriptions.Queries.GetBusinessSubscription;
using Rezervise.BackOffice.Api.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Rezervise.BackOffice.Api.Controllers
{
    /// <summary>
    /// Abonelik ve özellik yönetimi (doküman Modül 13).
    /// Yazma uçları mevcut domain komutlarını (CreatePlan/AssignSubscription/
    /// GrantFeatureOverride) IMediator ile sarmalayan admin handler'lara
    /// bağlanır; bu controller yalnızca HTTP eşlemesi yapar.
    ///
    /// Route notu: controller birden fazla kaynak grubunu (subscription-plans,
    /// features, businesses/...) taşııdığından şablonlar action seviyesinde
    /// verilir; sınıf seviyesinde taban "api/v1/admin" sabitlenir.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/v1/admin")]
    public class AdminSubscriptionController : BackOfficeControllerBase
    {
        private readonly IMediator _mediator;

        public AdminSubscriptionController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Tüm abonelik planlarını plan basına özellik listesiyle döndürür.</summary>
        [HttpGet("subscription-plans")]
        [Authorize(Policy = AdminPermissions.SubscriptionRead)]
        public async Task<IActionResult> GetSubscriptionPlans(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminSubscriptionPlansQuery(), cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Yeni abonelik planı oluşturur. Domain kuralları mevcut
        /// CreatePlanCommand üzerinde yürütülür; işlem denetimi yazılır.
        /// </summary>
        /// <returns>Oluşturulan planın ID'si</returns>
        [HttpPost("subscription-plans")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> CreateSubscriptionPlan(
            [FromBody] CreateSubscriptionPlanByAdminCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Paket adı, personel kapasitesi ve aylık/yıllık fiyatları günceller.
        /// Fiyat geçmişi silinmez; yeni tutar yeni fiyat satırıdır.
        /// </summary>
        [HttpPut("subscription-plans/{planId:guid}")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> UpdateSubscriptionPlan(
            Guid planId,
            [FromBody] UpdateSubscriptionPlanByAdminCommand command,
            CancellationToken cancellationToken)
        {
            command.PlanId = planId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// İşletmenin geçerli aboneliğini plan adı ve özellik listesiyle döndürür.
        /// Aktif abonelik yoksa Data null olan başarı cevabı döner.
        /// </summary>
        [HttpGet("businesses/{businessId:guid}/subscription")]
        [Authorize(Policy = AdminPermissions.SubscriptionRead)]
        public async Task<IActionResult> GetBusinessSubscription(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetBusinessSubscriptionQuery { BusinessId = businessId },
                cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value);
        }

        /// <summary>
        /// İşletmeye abonelik planı atar; varsa eski aktif abonelik Expired yapılır.
        /// </summary>
        /// <returns>Oluşturulan aboneliğin ID'si</returns>
        [HttpPost("businesses/{businessId:guid}/subscription/change")]
        [Authorize(Policy = AdminPermissions.SubscriptionUpdate)]
        public async Task<IActionResult> ChangeBusinessSubscription(
            Guid businessId,
            [FromBody] AssignSubscriptionByAdminCommand command,
            CancellationToken cancellationToken)
        {
            // İşletme kimliği route'tan gelir; gövdedeki değerin yerine geçer.
            command.BusinessId = businessId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// Platformda tanımlı tüm özellikleri listeler; plan ve override
        /// uçlarındaki özellik seçimi bu listeden yapılır.
        /// </summary>
        [HttpGet("features")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetFeatureDefinitions(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminFeatureDefinitionsQuery(), cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>İşletmeye verilmiş özellik override kararları listeler.</summary>
        [HttpGet("businesses/{businessId:guid}/features")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetBusinessFeatureOverrides(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetBusinessFeatureOverridesQuery { BusinessId = businessId },
                cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>
        /// İşletmeye özellik bazlı geçici erişim kararı (override) verir.
        /// </summary>
        /// <returns>Oluşturulan override kaydının ID'si</returns>
        [HttpPost("businesses/{businessId:guid}/feature-overrides")]
        [HttpPost("businesses/{businessId:guid}/features/feature-overrides")]
        [Authorize(Policy = AdminPermissions.FeatureOverride)]
        public async Task<IActionResult> GrantFeatureOverride(
            Guid businessId,
            [FromBody] GrantFeatureOverrideByAdminCommand command,
            CancellationToken cancellationToken)
        {
            // İşletme kimliği route'tan gelir; gövdedeki değerin yerine geçer.
            command.BusinessId = businessId;

            var result = await _mediator.Send(command, cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }

        /// <summary>İşletmenin son uç dönemdeki özellik kullanım sayıları.</summary>
        [HttpGet("businesses/{businessId:guid}/usage")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetBusinessFeatureUsage(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetBusinessFeatureUsageQuery { BusinessId = businessId },
                cancellationToken);

            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            return OkEnvelope(result.Value!);
        }
        /// <summary>Yeni özellik tanımı oluşturur (core veya add-on).</summary>
        [HttpPost("features")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> CreateFeature(
            [FromBody] CreateFeatureDefinitionByAdminCommand command,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>Mevcut özellik tanımını günceller.</summary>
        [HttpPut("features/{featureId:guid}")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> UpdateFeature(
            Guid featureId,
            [FromBody] UpdateFeatureDefinitionByAdminCommand command,
            CancellationToken cancellationToken)
        {
            command.Id = featureId;
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>Plan matrisini (özellik dahil/kota) tek istekte kaydeder.</summary>
        [HttpPut("subscription-plans/{planId:guid}/features")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> SavePlanFeatureMatrix(
            Guid planId,
            [FromBody] SavePlanFeatureMatrixCommand command,
            CancellationToken cancellationToken)
        {
            command.PlanId = planId;
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>Planın özellik matrisini döndürür.</summary>
        [HttpGet("subscription-plans/{planId:guid}/features")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetPlanFeatureMatrix(
            Guid planId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetAdminSubscriptionPlansQuery(), cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            if (failure is not null)
                return failure;

            var plan = result.Value!.FirstOrDefault(p => p.Id == planId);
            if (plan is null)
                return AdminFailureResult.FromError(Error.NotFound("Paket", planId.ToString()));

            return OkEnvelope(plan.Features);
        }

        /// <summary>Özellik fiyat geçmişini listeler.</summary>
        [HttpGet("features/{featureId:guid}/prices")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetFeaturePrices(
            Guid featureId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetFeaturePriceHistoryQuery { FeatureId = featureId }, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value!);
        }

        /// <summary>Özellik için yeni fiyat satırı ekler (geçmiş silinmez).</summary>
        [HttpPost("features/{featureId:guid}/prices")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> AddFeaturePrice(
            Guid featureId,
            [FromBody] AddFeaturePriceByAdminCommand command,
            CancellationToken cancellationToken)
        {
            command.FeatureId = featureId;
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>Mevcut fiyat satırını günceller.</summary>
        [HttpPut("features/{featureId:guid}/prices")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> UpdateFeaturePrice(
            Guid featureId,
            [FromBody] UpdateFeaturePriceByAdminCommand command,
            CancellationToken cancellationToken)
        {
            command.FeatureId = featureId;
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>İşletmenin efektif özellikleri, kaynağı, kotası ve kullanımı.</summary>
        [HttpGet("businesses/{businessId:guid}/entitlements")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetBusinessEntitlements(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetBusinessEntitlementsQuery { BusinessId = businessId }, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value!);
        }

        /// <summary>İşletmenin eklenti kayıtları (dönem, tutar, iptal tarihi).</summary>
        [HttpGet("businesses/{businessId:guid}/addons")]
        [Authorize(Policy = AdminPermissions.FeatureRead)]
        public async Task<IActionResult> GetBusinessAddOns(
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(
                new GetAdminBusinessAddOnsQuery { BusinessId = businessId }, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value!);
        }

        /// <summary>İşletmeye admin tarafından eklenti tanımlar.</summary>
        [HttpPost("businesses/{businessId:guid}/addons")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> GrantBusinessAddOn(
            Guid businessId,
            [FromBody] GrantFeatureAddOnByAdminCommand command,
            CancellationToken cancellationToken)
        {
            command.BusinessId = businessId;
            var result = await _mediator.Send(command, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value);
        }

        /// <summary>Admin: eklentiyi dönem sonunda veya hemen iadeyle iptal eder.</summary>
        [HttpPost("businesses/{businessId:guid}/addons/{id:guid}/cancel")]
        [Authorize(Policy = AdminPermissions.FeatureManage)]
        public async Task<IActionResult> CancelBusinessAddOn(
            Guid businessId,
            Guid id,
            [FromBody] AdminCancelAddOnRequest? body,
            CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new CancelFeatureAddOnCommand
            {
                BusinessId = businessId,
                AddOnId = id,
                Immediate = body?.Immediate ?? false
            }, cancellationToken);
            var failure = AdminFailureResult.FailureOrNull(result);
            return failure ?? OkEnvelope(result.Value!);
        }
    }

    /// <summary>Admin eklenti iptal gövdesi.</summary>
    public class AdminCancelAddOnRequest
    {
        public bool Immediate { get; set; }
    }
}
