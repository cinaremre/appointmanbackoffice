using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Features.Employees.Queries.GetTimeOffs;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Queries.GetTimeOffById
{
    public class GetTimeOffByIdQueryHandler
        : IRequestHandler<GetTimeOffByIdQuery, Result<EmployeeTimeOffDto>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IRepository<EmployeeTimeOff> _timeOffRepository;
        private readonly ICurrentUserService _currentUser;

        public GetTimeOffByIdQueryHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IRepository<EmployeeTimeOff> timeOffRepository,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _timeOffRepository = timeOffRepository;
            _currentUser = currentUser;
        }

        public async Task<Result<EmployeeTimeOffDto>> Handle(
            GetTimeOffByIdQuery request,
            CancellationToken cancellationToken)
        {
            try
            {
                var employee = await _employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
                if (employee is null || employee.IsDeleted)
                    return Result<EmployeeTimeOffDto>.Failure(
                        Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<EmployeeTimeOffDto>.Failure(
                        Error.NotFound("İşletme", employee.BusinessId.ToString()));

                var isManager = CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId);
                var isSelf = _currentUser.UserId.HasValue && employee.UserId == _currentUser.UserId.Value;

                if (!isManager && !isSelf)
                    return Result<EmployeeTimeOffDto>.Failure(
                        Error.Unauthorized("Bu izni görüntüleme yetkiniz yok."));

                var timeOff = await _timeOffRepository.GetByIdAsync(request.TimeOffId, cancellationToken);
                if (timeOff is null || timeOff.IsDeleted || timeOff.EmployeeId != request.EmployeeId)
                    return Result<EmployeeTimeOffDto>.Failure(
                        Error.NotFound("İzin", request.TimeOffId.ToString()));

                return Result<EmployeeTimeOffDto>.Success(GetTimeOffsQueryHandler.ToDto(timeOff));
            }
            catch (Exception ex)
            {
                return Result<EmployeeTimeOffDto>.Failure(
                    Error.Internal("İzin getirilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}
