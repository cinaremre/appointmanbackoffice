using Rezervise.Application.Common.Interfaces;
using Rezervise.Application.Common.Models;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Exceptions;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using MediatR;

namespace Rezervise.Application.Features.Users.Commands.ForgotPassword
{
    /// <summary>
    /// Şifre sıfırlama kodunu SMS ile gönderir. Numara kayıtlı değilse de
    /// başarılı yanıt döner; hesap varlığı sızdırılmaz. Gönderim sıklığı
    /// numaradan bağımsız olarak uygulanır.
    /// </summary>
    public class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand, Result<bool>>
    {
        private readonly IRepository<User> _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordResetCodeService _passwordResetCodeService;
        private readonly IPasswordResetRequestLimiter _requestLimiter;
        private readonly ISmsCodeSender _smsCodeSender;
        private readonly IDateTimeService _dateTimeService;
        private readonly OtpOptions _otpOptions;

        public ForgotPasswordCommandHandler(
            IRepository<User> userRepository,
            IUnitOfWork unitOfWork,
            IPasswordResetCodeService passwordResetCodeService,
            IPasswordResetRequestLimiter requestLimiter,
            ISmsCodeSender smsCodeSender,
            IDateTimeService dateTimeService,
            OtpOptions otpOptions)
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _passwordResetCodeService = passwordResetCodeService;
            _requestLimiter = requestLimiter;
            _smsCodeSender = smsCodeSender;
            _dateTimeService = dateTimeService;
            _otpOptions = otpOptions;
        }

        public async Task<Result<bool>> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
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

            try
            {
                var utcNow = _dateTimeService.UtcNow;
                var cooldown = TimeSpan.FromSeconds(_otpOptions.ResendCooldownSeconds);

                // Limit hesabın varlığından bağımsız uygulanır; bilinmeyen numara
                // da aynı 429 yanıtını alır.
                if (!_requestLimiter.TryAcquire(phone.Value, utcNow, cooldown, out var retryAfterSeconds))
                {
                    return Result<bool>.Failure(Error.TooManyRequests(
                        "PasswordReset.SmsRateLimited", retryAfterSeconds, retryAfterSeconds));
                }

                var users = await _userRepository.FindAsync(
                    u => u.PhoneNumber == phone && !u.IsDeleted,
                    cancellationToken);

                var user = users.FirstOrDefault();

                // Hesap yoksa sessizce başarılı dön; SMS gönderilmez.
                if (user is null)
                    return Result<bool>.Success(true);

                var code = _passwordResetCodeService.IssueCode(user, utcNow);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                try
                {
                    await _smsCodeSender.SendAsync(user.PhoneNumber.Value, code, cancellationToken);
                }
                catch (Exception)
                {
                    // SMS hatası hesap varlığını veya akış sonucunu değiştirmez.
                }

                return Result<bool>.Success(true);
            }
            catch (DomainException ex)
            {
                return Result<bool>.Failure(Error.Validation(ex.Key));
            }
            catch (Exception)
            {
                // Kod ve parola asla loglanmaz; iç detay istemciye dönmez.
                return Result<bool>.Failure(
                    Error.Internal("PasswordReset.ForgotFailed"));
            }
        }
    }
}
