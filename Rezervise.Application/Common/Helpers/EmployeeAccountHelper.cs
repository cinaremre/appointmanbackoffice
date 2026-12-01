using Rezervise.Application.Common.Results;
using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;
using Rezervise.Domain.Interfaces;
using Rezervise.Domain.ValueObjects;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Rezervise.Application.Common.Helpers
{
    /// <summary>
    /// Çalışan için kullanıcı hesabı oluşturma yardımcısı. Hesap, çalışanın
    /// e-postası (kullanıcı adı) ve telefonuyla oluşturulur; hem e-posta hem
    /// telefon doğrulanmış kabul edilir, böylece kullanıcı hemen giriş yapabilir.
    /// </summary>
    public static class EmployeeAccountHelper
    {
        /// <summary>
        /// Çalışan için <see cref="EnumUserRole.Employee"/> rolünde bir kullanıcı
        /// hesabı oluşturur (henüz kaydedilmez, çağıran SaveChanges yapar).
        /// </summary>
        public static async Task<Result<User>> CreateAccountAsync(
            IRepository<User> userRepository,
            string firstName,
            string lastName,
            string email,
            string phoneNumber,
            string password,
            CancellationToken cancellationToken)
        {
            var accountEmail = new Email(email);
            var phone = new PhoneNumber(phoneNumber);

            var existingByEmail = await userRepository.FindAsync(
                u => u.Email == accountEmail && !u.IsDeleted, cancellationToken);

            if (existingByEmail.Any())
                return Result<User>.Failure(Error.Conflict("User.EmailTaken"));

            var existingByPhone = await userRepository.FindAsync(
                u => u.PhoneNumber == phone && !u.IsDeleted, cancellationToken);

            if (existingByPhone.Any())
                return Result<User>.Failure(Error.Conflict("User.PhoneTaken"));

            var user = new User(firstName, lastName, accountEmail, phone, EnumUserRole.Employee);
            user.SetPasswordHash(BCryptNet.HashPassword(password));
            user.VerifyEmail();
            user.VerifyPhone();

            await userRepository.AddAsync(user, cancellationToken);

            return Result<User>.Success(user);
        }
    }
}
