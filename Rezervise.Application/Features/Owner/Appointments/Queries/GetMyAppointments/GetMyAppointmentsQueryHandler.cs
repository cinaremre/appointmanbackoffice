using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Admin.Common;
using Rezervise.Application.Features.Owner.Common;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Owner.Appointments.Queries.GetMyAppointments
{
    /// <summary>
    /// İşletme sahibinin randevu listesi. Sahiplik OwnerScope ile
    /// doğrulanır; randevular yalnızca istenen işletmenin kayıtlarından
    /// gelir.
    /// </summary>
    public class GetMyAppointmentsQueryHandler
        : IRequestHandler<GetMyAppointmentsQuery, Result<AdminPagedResult<OwnerAppointmentListItemDto>>>
    {
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly ICurrentUserService _currentUser;

        public GetMyAppointmentsQueryHandler(
            IRepository<Business> businessRepository,
            IRepository<Appointment> appointmentRepository,
            ICurrentUserService currentUser)
        {
            _businessRepository = businessRepository;
            _appointmentRepository = appointmentRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<AdminPagedResult<OwnerAppointmentListItemDto>>> Handle(
            GetMyAppointmentsQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                // 1. Sahiplik: işletme JWT sahibine ait olmalı.
                var owned = await OwnerScope.FindOwnedBusinessAsync(
                    _businessRepository, _currentUser, request.BusinessId, cancellationToken);

                if (owned.IsFailure)
                    return Result<AdminPagedResult<OwnerAppointmentListItemDto>>.Failure(owned.Error!);

                // 2. Sayfalama kuralları backoffice ortak sınırlarından gelir.
                var page = AdminPaging.NormalizePage(request.Page);
                var pageSize = AdminPaging.ClampPageSize(request.PageSize);

                var businessId = request.BusinessId;
                var status = request.Status;
                var fromDate = request.FromDate;
                var toDate = request.ToDate;

                // 3. Filtre: işletme + durum + tarih aralığı (dahil).
                var appointments = await _appointmentRepository.FindWithIncludesAsync(
                    a => a.BusinessId == businessId
                        && !a.IsDeleted
                        && (status == null || a.Status == status)
                        && (fromDate == null || a.AppointmentDate >= fromDate)
                        && (toDate == null || a.AppointmentDate <= toDate), new[] { "ResourceAssignments" },
                    cancellationToken);

                // 4. En yeni randevu önce; karışıklığı önlemek için Id sırası.
                var ordered = appointments
                    .OrderByDescending(a => a.AppointmentDate)
                    .ThenBy(a => a.Id)
                    .ToList();

                var items = ordered
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(a => new OwnerAppointmentListItemDto
                    {
                        Id = a.Id,
                        UserId = a.UserId,
                        SeriesId = a.SeriesId,
                        GuestName = a.UserId == null ? a.GuestFirstName + " " + a.GuestLastName : null,
                        ResourceIds = a.ResourceAssignments.Where(x => !x.IsDeleted).Select(x => x.ResourceId).ToArray(),
                        GroupSize = a.GroupSize,
                        FinalPrice = a.FinalPrice,
                        Currency = a.Currency,
                        EmployeeId = a.EmployeeId,
                        ServiceId = a.ServiceId,
                        AppointmentDate = a.AppointmentDate,
                        Status = a.Status,
                        Notes = a.Notes
                    })
                    .ToList();

                return Result<AdminPagedResult<OwnerAppointmentListItemDto>>.Success(
                    new AdminPagedResult<OwnerAppointmentListItemDto>
                    {
                        Items = items,
                        Page = page,
                        PageSize = pageSize,
                        TotalCount = ordered.Count
                    });
            }
            catch (Exception ex)
            {
                return Result<AdminPagedResult<OwnerAppointmentListItemDto>>.Failure(
                    Error.Internal("Randevular listelenirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
