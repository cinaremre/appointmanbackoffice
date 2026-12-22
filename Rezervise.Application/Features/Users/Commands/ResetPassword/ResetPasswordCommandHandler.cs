using System.Data;
using BCryptNet = BCrypt.Net.BCrypt;
using MediatR;
using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Results;
using Rezervise.Application.Common.Security;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;

namespace Rezervise.Application.Features.Users.Commands.ResetPassword
{
    /// <summary>
    /// Telefon numarasına ve şifre sıfırlama amacına özel kodu doğrular,
    /// parolayı günceller, kodu tüketir ve refresh token'i iptal eder.
    /// Parola güncelleme ile kod tüketimi aynı SERIALIZABLE transaction
    /// içinde atomik olarak yapılır; eş zamanlı iki istekten yalnızca biri
    /// kodu kullanabilir.
    /// </summary>
    public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result<bool>>
    {
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordResetCodeService _passwordResetCodeService;
        private readonly IDateTimeService _dateTimeService;

        public ResetPasswordCommandHandler(
            IRepository<User> userRepository,
            IUnitOfWork unitOfWork,
            IPasswordResetCodeService passwordResetCodeService,
            IDateTimeService dateTimeService)
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _passwordResetCodeService = passwordResetCodeService;
            _dateTimeService = dateTimeService;
        }

        public async Task<Result<bool>> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {
            PhoneNumber phone;

            try
            {
                phone = new PhoneNumber(request.PhoneNumber);
            }
            catch (DomainException)
            {
                return Result<bool>.Failure(Error.Validation("PasswordReset.InvalidPhoneNumber"));
            }

            // Validasyon pipeline'ı dışında çağrılan handler'larda da politika uygulanır.
            if (!PasswordPolicy.IsStrong(request.NewPassword))
                return Result<bool>.Failure(Error.Validation("PasswordReset.WeakPassword"));

            try
            {
                // Hash hesaplaması transaction ve kilit dışında yapılır.
                var passwordHash = BCryptNet.HashPassword(request.NewPassword);
                var utcNow = _dateTimeService.UtcNow;

                var result = await _unitOfWork.ExecuteInTransactionAsync(async token =>
                {
                    var users = await _userRepository.FindAsync(
                        u => u.PhoneNumber == phone && !u.IsDeleted,
                        token);

                    var user = users.FirstOrDefault();

                    // Bilinmeyen numara da aynı geçersiz kod hatasını alır.
                    if (user is null)
                        return Result<bool>.Failure(Error.Validation("PasswordReset.InvalidCode"));

                    var verification = _passwordResetCodeService.VerifyCode(user, request.Code, utcNow);

                    if (!verification.Success)
                    {
                        // Deneme sayacı artışı başarısız denemede de kalıcı olmalı.
                        await _unitOfWork.SaveChangesAsync(token);
                        return Result<bool>.Failure(Error.Validation(verification.ErrorKey!));
                    }

                    user.ChangePassword(passwordHash, "PasswordReset");
                    user.RevokeRefreshToken(utcNow);
                    _passwordResetCodeService.MarkConsumed(user, utcNow);

                    await _unitOfWork.SaveChangesAsync(token);

                    return Result<bool>.Success(true);
                }, IsolationLevel.Serializable, cancellationToken);

                return result;
            }
            catch (DomainException ex)
            {
                return Result<bool>.Failure(Error.BusinessRule(ex.Key));
            }
            catch (Exception)
            {
                // Kod ve parola asla loglanmaz; iç detay istemciye dönmez.
                return Result<bool>.Failure(Error.Internal("PasswordReset.ResetFailed"));
            }
        }
    }
}
