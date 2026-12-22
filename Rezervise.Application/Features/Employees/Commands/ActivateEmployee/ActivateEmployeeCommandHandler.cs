using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using MediatR;

namespace Rezervise.Application.Features.Employees.Commands.ActivateEmployee
{
    public class ActivateEmployeeCommandHandler : IRequestHandler<ActivateEmployeeCommand, Result<Guid>>
    {
        private readonly IRepository<Employee> _employeeRepository;
        private readonly IRepository<Business> _businessRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;

        public ActivateEmployeeCommandHandler(
            IRepository<Employee> employeeRepository,
            IRepository<Business> businessRepository,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser)
        {
            _employeeRepository = employeeRepository;
            _businessRepository = businessRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
        }

        public async Task<Result<Guid>> Handle(ActivateEmployeeCommand request, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Çalışan kontrolü (çalışma saatleri sahip kaydı geri
                //    açılırken randevu kabul edebilirliği belirlemek için yüklenir).
                var employees = await _employeeRepository.FindWithIncludesAsync(
                    e => e.Id == request.EmployeeId && !e.IsDeleted,
                    new[] { nameof(Employee.WorkingHours) },
                    cancellationToken);

                var employee = employees.FirstOrDefault();
                if (employee is null)
                    return Result<Guid>.Failure(Error.NotFound("Çalışan", request.EmployeeId.ToString()));

                // 2. İşletme, çalışanın veritabanındaki kaydı üzerinden bulunur;
                //    istek gövdesindeki BusinessId veya OwnerId yetki kaynağı değildir.
                var business = await _businessRepository.GetByIdAsync(employee.BusinessId, cancellationToken);
                if (business is null)
                    return Result<Guid>.Failure(Error.NotFound("İşletme", employee.BusinessId.ToString()));

                // 3. Yetki kontrolü: sahiplik JWT kimliği ve veritabanındaki
                //    işletme sahibi ilişkisi üzerinden doğrulanır.
                if (!CallerAuthorization.CanActForBusiness(_currentUser, business.OwnerId))
                    return Result<Guid>.Failure(Error.Unauthorized("Bu çalışanı aktif etme yetkiniz yok."));

                // 4. Gövdede farklı bir işletme belirtilmişse kapsam dışıdır.
                if (request.BusinessId != Guid.Empty && request.BusinessId != employee.BusinessId)
                    return Result<Guid>.Failure(Error.BusinessRule("Çalışan bu işletmeye ait değil."));

                // 5. İşten ayrılan personel yeniden aktifleştirilemez. Ancak
                //    işletme sahibinin kendi çalışan kaydı sahipliği kaybetmez
                //    ve yeniden aktifleştirilebilir.
                var isOwnerRecord = employee.UserId.HasValue
                    && employee.UserId.Value == business.OwnerId;

                if (employee.DeactivatedAt.HasValue)
                {
                    if (!isOwnerRecord)
                    {
                        return Result<Guid>.Failure(new Error(
                            "EMPLOYEE_REACTIVATION_NOT_ALLOWED",
                            "İşten ayrılan personel yeniden aktifleştirilemez. Yeni personel kaydı oluşturun.")
                        {
                            Key = "EMPLOYEE_REACTIVATION_NOT_ALLOWED"
                        });
                    }

                    employee.ReactivateOwnerRecord();
                }
                else
                {
                    employee.Activate();
                }

                // 6. Kaydet
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                return Result<Guid>.Success(employee.Id);
            }
            catch (DomainException ex)
            {
                return Result<Guid>.Failure(Error.BusinessRule(ex.Message));
            }
            catch (Exception ex)
            {
                return Result<Guid>.Failure(Error.Internal("Çalışan aktif edilirken bir hata oluştu.", ex.Message));
            }
        }
    }
}