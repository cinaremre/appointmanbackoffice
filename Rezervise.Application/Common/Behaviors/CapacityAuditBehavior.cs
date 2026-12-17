using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Capacity;
using Rezervise.Application.Features.Features.Commands.SetFeaturePreference;
using Rezervise.Application.Features.Subscriptions.Commands.CancelFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.ChangeAddOnQuantity;
using Rezervise.Application.Features.Subscriptions.Commands.PurchaseFeatureAddOn;
using Rezervise.Application.Features.Subscriptions.Commands.RevertAddOnCancellation;

namespace Rezervise.Application.Common.Behaviors;

public sealed class CapacityAuditBehavior<TRequest, TResponse>(ICurrentUserService caller, IWorkflowAuditSink audit)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var result = await next();
        if (result is not IResult { IsSuccess: true }) return result;
        // Jetonlar, müşteri bilgileri, şablon metni ve telefon numarası denetime yazılmaz.
        var change = request switch
        {
            PurchaseFeatureAddOnCommand q => (q.BusinessId, $"{q.FeatureCode} x{q.Quantity}"),
            CancelFeatureAddOnCommand q => (q.BusinessId, $"{q.AddOnId} immediate={q.Immediate}"),
            RevertAddOnCancellationCommand q => (q.BusinessId, q.AddOnId.ToString()),
            ChangeAddOnQuantityCommand q => (q.BusinessId, $"{q.AddOnId} x{q.Quantity}"),
            SetFeaturePreferenceCommand q => (q.BusinessId, $"{q.Code} enabled={q.Enabled}"),
            PolicyRequest { Input: not null } q => (q.BusinessId, "policy"),
            MessagingRequest q when q.Settings != null || q.Template != null => (q.BusinessId, q.Section),
            WaitlistQuery { Input: not null } q => (q.BusinessId, "settings"),
            PricingRules q when q.Input != null || q.Id != null => (q.BusinessId, q.Id?.ToString() ?? "create"),
            ReviewBlacklist { Entry: not null } q => (q.BusinessId, "review " + q.Entry),
            QueueRequest { Id: not null } q => (q.BusinessId, q.Action ?? "update"),
            Offers q when q.Order != null || q.Trial != null => (q.BusinessId, q.Bundle ?? q.Trial ?? ""),
            GroupLimit q => (q.BusinessId, q.ServiceId.ToString()),
            ResourcesRequest q when q.Input != null || q.Id != null => (q.BusinessId, q.Id?.ToString() ?? "create"),
            SeriesRequest q when q.Input != null || q.Id != null => (q.BusinessId, q.Action ?? "create"),
            RebookRequest { Settings: not null } q => (q.BusinessId, "settings"),
            ReplyRequest q when q.Action != "read" => (q.ReviewId, q.Action),
            _ => (Guid.Empty, "")
        };
        if (change.Item1 != Guid.Empty)
            audit.Record(typeof(TRequest).Name, Guid.NewGuid(), change.Item1, $"actor={caller.UserId} {change.Item2}");
        return result;
    }
}
