using System.Reflection;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;
using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Common;

namespace Rezervise.Application.Common.Behaviors
{
    /// <summary>
    /// Premium modül handler'larını tek noktadan feature gate'e bağlar.
    /// İstek namespace'ine göre özellik kodu çözülür ve businessId üzerinden
    /// IFeatureAccessService.EnsureEnabledAsync çalıştırılır. Kapalıysa
    /// handler hiç çağrılmaz; dolayısıyla yan etki oluşmaz.
    /// Platform yöneticileri (Admin/SuperAdmin) ve özellik kodu eşleşmeyen
    /// istekler etkilenmez.
    /// </summary>
    public class FeatureGateBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        private static readonly (string NamespaceSegment, string FeatureCode)[] Rules =
        {
            (".Features.Owner.Stock.Queries.GetMyPackages.", FeatureCodes.ServicePackages),
            (".Features.Owner.Stock.", FeatureCodes.StockManagement),
            (".Features.Owner.Finance.", FeatureCodes.CashManagement),
            (".Features.Inventory.", FeatureCodes.StockManagement),
            (".Features.Cash.", FeatureCodes.CashManagement),
            (".Features.Sales.", FeatureCodes.CashManagement),
            (".Features.Commissions.", FeatureCodes.CommissionManagement),
            (".Features.Packages.", FeatureCodes.ServicePackages),
            (".Features.Imports.", FeatureCodes.DataImport),
            (".Features.Marketing.", FeatureCodes.MarketingAttribution),
            (".Features.Reengagement.", FeatureCodes.ReengagementAutomation)
        };

        private readonly IFeatureAccessService _featureAccess;
        private readonly IUnitOfWork? _db;
        private readonly ICurrentUserService _currentUser;

        public FeatureGateBehavior(
            IFeatureAccessService featureAccess,
            ICurrentUserService currentUser, IUnitOfWork? db = null)
        {
            _featureAccess = featureAccess;
            _currentUser = currentUser;
            _db = db;
        }

        public async Task<TResponse> Handle(
            TRequest request,
            RequestHandlerDelegate<TResponse> next,
            CancellationToken cancellationToken)
        {
            var responseType = typeof(TResponse);
            var isResult = responseType == typeof(Result)
                || (responseType.IsGenericType
                    && responseType.GetGenericTypeDefinition() == typeof(Result<>));

            if (!isResult || CallerAuthorization.IsAdministrator(_currentUser))
                return await next();

            var featureCode = ResolveFeatureCode(request.GetType().FullName);
            if (featureCode is null)
                return await next();

            var businessId = ExtractBusinessId(request) ?? await ResolveOwnerAsync(request, cancellationToken);
            if (businessId is null || businessId == Guid.Empty)
                return CreateFailure(Error.Forbidden("İşletme kapsamı doğrulanamadı."));

            var gate = await _featureAccess.EnsureEnabledAsync(
                businessId.Value, featureCode, cancellationToken);

            if (gate.IsFailure)
                return CreateFailure(gate.Error!);

            return await next();
        }

        private static string? ResolveFeatureCode(string? fullName)
        {
            if (string.IsNullOrEmpty(fullName))
                return null;

            foreach (var (segment, code) in Rules)
            {
                if (fullName!.Contains(segment, StringComparison.Ordinal))
                    return code;
            }

            return null;
        }

        private async Task<Guid?> ResolveOwnerAsync(TRequest request, CancellationToken ct)
        {
            if (_db == null) return null;
            return request switch
            {
                Rezervise.Application.Features.Cash.Commands.AddCashMovement.AddCashMovementCommand x => (await _db.Repository<CashSession>().GetByIdAsync(x.CashSessionId, ct))?.BusinessId,
                Rezervise.Application.Features.Cash.Commands.CloseCashSession.CloseCashSessionCommand x => (await _db.Repository<CashSession>().GetByIdAsync(x.CashSessionId, ct))?.BusinessId,
                Rezervise.Application.Features.Cash.Commands.OpenCashSession.OpenCashSessionCommand x => (await _db.Repository<CashRegister>().GetByIdAsync(x.CashRegisterId, ct))?.BusinessId,
                Rezervise.Application.Features.Cash.Commands.SetCashRegisterActive.SetCashRegisterActiveCommand x => (await _db.Repository<CashRegister>().GetByIdAsync(x.CashRegisterId, ct))?.BusinessId,
                Rezervise.Application.Features.Sales.Commands.RefundPayment.RefundPaymentCommand x => (await _db.Repository<Payment>().GetByIdAsync(x.PaymentId, ct))?.BusinessId,
                Rezervise.Application.Features.Imports.Commands.ExecuteImportJob.ExecuteImportJobCommand x => (await _db.Repository<ImportJob>().GetByIdAsync(x.ImportJobId, ct))?.BusinessId,
                Rezervise.Application.Features.Imports.Queries.GetImportJobResult.GetImportJobResultQuery x => (await _db.Repository<ImportJob>().GetByIdAsync(x.ImportJobId, ct))?.BusinessId,
                Rezervise.Application.Features.Marketing.Commands.RecordCampaignSpend.RecordCampaignSpendCommand x => (await _db.Repository<MarketingCampaign>().GetByIdAsync(x.CampaignId, ct))?.BusinessId,
                Rezervise.Application.Features.Marketing.Queries.GetCampaignRoi.GetCampaignRoiQuery x => (await _db.Repository<MarketingCampaign>().GetByIdAsync(x.CampaignId, ct))?.BusinessId,
                Rezervise.Application.Features.Packages.Commands.PurchasePackage.PurchasePackageCommand x => (await _db.Repository<ServicePackage>().GetByIdAsync(x.ServicePackageId, ct))?.BusinessId,
                Rezervise.Application.Features.Packages.Commands.ReservePackageSession.ReservePackageSessionCommand x => (await _db.Repository<CustomerPackage>().GetByIdAsync(x.CustomerPackageId, ct))?.BusinessId,
                Rezervise.Application.Features.Packages.Commands.ConsumePackageSession.ConsumePackageSessionCommand x => (await _db.Repository<CustomerPackage>().GetByIdAsync(x.CustomerPackageId, ct))?.BusinessId,
                Rezervise.Application.Features.Packages.Commands.ReleasePackageSession.ReleasePackageSessionCommand x => (await _db.Repository<Appointment>().GetByIdAsync(x.AppointmentId, ct))?.BusinessId,
                Rezervise.Application.Features.Packages.Queries.GetCustomerPackageBalance.GetCustomerPackageBalanceQuery x => (await _db.Repository<CustomerPackage>().GetByIdAsync(x.CustomerPackageId, ct))?.BusinessId,
                _ => null
            };
        }

        private static Guid? ExtractBusinessId(TRequest request)
        {
            var property = request.GetType().GetProperty(
                "BusinessId", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);

            if (property is null)
                return null;

            var value = property.GetValue(request);
            return value is Guid guid ? guid : null;
        }

        private static TResponse CreateFailure(Error error)
        {
            var responseType = typeof(TResponse);

            if (responseType == typeof(Result))
                return (TResponse)(object)Result.Failure(error);

            if (responseType.IsGenericType && responseType.GetGenericTypeDefinition() == typeof(Result<>))
            {
                var failure = responseType.GetMethod(
                    "Failure", BindingFlags.Public | BindingFlags.Static, new[] { typeof(Error) });

                if (failure is not null)
                    return (TResponse)failure.Invoke(null, new object[] { error })!;
            }

            throw new InvalidOperationException(
                $"FeatureGateBehavior Result dışı yanıt tipini kapılayamaz: {responseType.Name}");
        }
    }
}
