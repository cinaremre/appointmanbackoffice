using Rezervise.Application.Common.Authorization;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Interfaces;

namespace Rezervise.Application.Features.Owner.Common
{
    /// <summary>
    /// İşletme üyeliği doğrulaması: sahip, aynı işletmedeki çalışan veya
    /// platform yöneticisi işletme kapsamına erişebilir.
    /// </summary>
    public static class BusinessMembership
    {
        public static async Task<Result<Business>> EnsureMemberAsync(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            ICurrentUserService currentUser,
            Guid businessId,
            CancellationToken cancellationToken,
            bool allowEmployee = true)
        {
            if (!currentUser.IsAuthenticated || currentUser.UserId is null)
                return Result<Business>.Failure(Error.Unauthorized("Auth.Unauthorized"));

            var business = await businessRepository.GetByIdAsync(businessId, cancellationToken);

            if (business is null || business.IsDeleted)
                return Result<Business>.Failure(Error.Forbidden("Bu işletmeye erişim yetkiniz yok."));

            var userId = currentUser.UserId.Value;

            if (CallerAuthorization.IsAdministrator(currentUser) || business.OwnerId == userId)
                return Result<Business>.Success(business);

            if (allowEmployee)
            {
                var employees = await employeeRepository.FindAsync(
                    e => e.BusinessId == businessId
                        && e.UserId == userId
                        && !e.IsDeleted,
                    cancellationToken);

                if (employees.Count > 0)
                    return Result<Business>.Success(business);
            }

            return Result<Business>.Failure(Error.Forbidden("Bu işletmeye erişim yetkiniz yok."));
        }

        public static async Task<Result<Business>> EnsureOwnerAsync(
            IRepository<Business> businessRepository,
            IRepository<Employee> employeeRepository,
            ICurrentUserService currentUser,
            Guid businessId,
            CancellationToken cancellationToken)
        {
            var member = await EnsureMemberAsync(
                businessRepository, employeeRepository, currentUser, businessId,
                cancellationToken, allowEmployee: false);

            if (member.IsFailure)
                return member;

            var userId = currentUser.UserId!.Value;

            if (!CallerAuthorization.IsAdministrator(currentUser)
                && member.Value!.OwnerId != userId)
            {
                return Result<Business>.Failure(Error.Forbidden(
                    "Bu işlem yalnızca işletme sahibi tarafından yapılabilir."));
            }

            return member;
        }
    }
}
