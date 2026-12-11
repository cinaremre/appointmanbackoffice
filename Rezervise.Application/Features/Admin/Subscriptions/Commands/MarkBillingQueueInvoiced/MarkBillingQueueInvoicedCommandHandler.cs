using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Subscriptions.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Admin.Subscriptions.Commands.MarkBillingQueueInvoiced
{
    /// <summary>Faturalandırma kuyruğundaki ödemeyi "faturası kesildi" yapar.</summary>
    public class MarkBillingQueueInvoicedCommand
        : IRequest<Result<SubscriptionPaymentDto>>
    {
        public Guid PaymentId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }

    public class MarkBillingQueueInvoicedCommandHandler
        : IRequestHandler<MarkBillingQueueInvoicedCommand, Result<SubscriptionPaymentDto>>
    {
        private readonly IRepository<SubscriptionPayment> _paymentRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly IAdminAuditSink _auditSink;
        private readonly IAdminAuditContext _auditContext;
        private readonly IDateTimeService _dateTime;

        public MarkBillingQueueInvoicedCommandHandler(
            IRepository<SubscriptionPayment> paymentRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            IAdminAuditSink auditSink,
            IAdminAuditContext auditContext,
            IDateTimeService dateTime)
        {
            _paymentRepository = paymentRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _auditSink = auditSink;
            _auditContext = auditContext;
            _dateTime = dateTime;
        }

        public async Task<Result<SubscriptionPaymentDto>> Handle(
            MarkBillingQueueInvoicedCommand request,
            CancellationToken cancellationToken)
        {
            try
            {
                var payment = await _paymentRepository.GetByIdAsync(request.PaymentId, cancellationToken);

                if (payment is null)
                    return Result<SubscriptionPaymentDto>.Failure(
                        Error.NotFound("Ödeme", request.PaymentId.ToString()));

                if (payment.IsRefund)
                    return Result<SubscriptionPaymentDto>.Failure(
                        Error.BusinessRule("İade kaydı faturalandırılamaz."));

                if (payment.Status != EnumSubscriptionPaymentStatus.Paid)
                    return Result<SubscriptionPaymentDto>.Failure(
                        Error.BusinessRule("Yalnızca ödenmiş kayıt faturalandırılabilir."));

                if (payment.InvoiceStatus == EnumInvoiceStatus.Invoiced)
                    return Result<SubscriptionPaymentDto>.Failure(
                        Error.Conflict("Bu ödeme zaten faturalandırılmış."));

                var oldValues = $"InvoiceStatus={payment.InvoiceStatus}; InvoiceNumber={payment.InvoiceNumber}";

                payment.MarkInvoiced(request.InvoiceNumber, _dateTime.UtcNow);
                await _paymentRepository.UpdateAsync(payment, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                await AdminAuditRecorder.RecordAsync(
                    _auditSink,
                    _auditContext,
                    _currentUser.UserId,
                    payment.BusinessId,
                    "SubscriptionPayment",
                    payment.Id.ToString(),
                    "InvoiceIssued",
                    oldValues,
                    $"InvoiceStatus={payment.InvoiceStatus}; InvoiceNumber={payment.InvoiceNumber}",
                    request.Reason,
                    cancellationToken);

                return Result<SubscriptionPaymentDto>.Success(SubscriptionMapping.ToPayment(payment));
            }
            catch (DomainException ex)
            {
                return Result<SubscriptionPaymentDto>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<SubscriptionPaymentDto>.Failure(
                    Error.Internal("Fatura işaretlenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
