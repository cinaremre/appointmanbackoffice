using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Common.Serialization;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.AppointmentHistories.Queries.GetByAppointment
{
    public class GetAppointmentHistoryByAppointmentQueryHandler : IRequestHandler<GetAppointmentHistoryByAppointmentQuery, Result<List<AppointmentHistoryDto>>>
    {
        private readonly IRepository<AppointmentHistory> _historyRepository;

        public GetAppointmentHistoryByAppointmentQueryHandler(IRepository<AppointmentHistory> historyRepository)
        {
            _historyRepository = historyRepository;
        }

        public async Task<Result<List<AppointmentHistoryDto>>> Handle(GetAppointmentHistoryByAppointmentQuery request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Randevunun tüm geçmişini getir
                var histories = await _historyRepository.FindAsync(
                    h => h.AppointmentId == request.AppointmentId && !h.IsDeleted,
                    cancellationToken);

                // 2. Zamana göre sırala (en yeni en başta)
                var sortedHistories = histories
                    .OrderByDescending(h => h.ChangedAt)
                    .ToList();

                // 3. DTO'ya dönüştür
                var dtos = sortedHistories.Select(h => new AppointmentHistoryDto
                {
                    Id = h.Id,
                    AppointmentId = h.AppointmentId,
                    OldStatus = h.OldStatus,
                    NewStatus = h.NewStatus,
                    ChangeReason = h.ChangeReason,
                    ChangedAt = h.ChangedAt,
                    ChangedBy = h.ChangedBy,
                    IpAddress = h.IpAddress,
                    UserAgent = h.UserAgent,
                    AdditionalData = h.AdditionalData,
                    OldStatusName = EnumDisplayNames.Get(h.OldStatus),
                    NewStatusName = EnumDisplayNames.Get(h.NewStatus)
                }).ToList();

                return Result<List<AppointmentHistoryDto>>.Success(dtos);
            }
            catch (Exception ex)
            {
                return Result<List<AppointmentHistoryDto>>.Failure(
                    Error.Internal("Randevu geçmişi getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}