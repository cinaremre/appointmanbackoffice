using Rezervise.Application.Common.Results;
using MediatR;
using System.Text.Json.Serialization;

namespace Rezervise.Application.Features.Appointments.Commands.CreateAppointment
{
    /// <summary>
    /// Randevu oluşturma isteği. Müşteri iki biçimden biriyle tanımlanır:
    /// kayıtlı kullanıcı kimliği (<see cref="UserId"/>) veya misafir ad-soyad
    /// (<see cref="GuestFirstName"/> + <see cref="GuestLastName"/>).
    /// İki biçim birlikte gönderilirse istek alan bazlı 400 ile reddedilir.
    /// </summary>
    public class CreateAppointmentCommand : IRequest<Result<Guid>>
    {
        // Kim oluşturuyor? (JWT'den alınacak)
        [JsonIgnore]
        public Guid RequesterId { get; set; }

        /// <summary>
        /// Randevu sahibi kayıtlı kullanıcının kimliği. Misafir randevuda
        /// gönderilmez veya null bırakılır; bu durumda
        /// <see cref="GuestFirstName"/> ve <see cref="GuestLastName"/> zorunludur.
        /// </summary>
        public Guid? UserId { get; set; }

        /// <summary>
        /// Misafir müşterinin adı. Yalnızca <see cref="UserId"/> gönderilmediğinde
        /// kullanılır; 2-50 karakter.
        /// </summary>
        public string? GuestFirstName { get; set; }

        /// <summary>
        /// Misafir müşterinin soyadı. Yalnızca <see cref="UserId"/> gönderilmediğinde
        /// kullanılır; 2-50 karakter.
        /// </summary>
        public string? GuestLastName { get; set; }

        /// <summary>
        /// Misafir müşterinin telefon numarası. Yalnızca <see cref="UserId"/>
        /// gönderilmediğinde kullanılır ve bu durumda zorunludur; işletmenin
        /// randevu sahibine ulaşabilmesi için gereklidir. "0555 111 22 33" ve
        /// "+90 555 111 22 33" gibi yazımlar kabul edilir, kanonik biçimde saklanır.
        /// </summary>
        public string? GuestPhoneNumber { get; set; }

        public int GroupSize { get; set; } = 1;
        [JsonIgnore]
        public Guid? SeriesId { get; set; }
        [JsonIgnore]
        internal Guid? WalkInId { get; set; }
        [JsonIgnore]
        internal Guid? WaitlistOfferId { get; set; }
        [JsonIgnore]
        internal Guid? ProposalId { get; set; }
        public Guid BusinessId { get; set; }
        public Guid ServiceId { get; set; }
        public Guid EmployeeId { get; set; }
        public DateTime AppointmentDate { get; set; }
        public string? Notes { get; set; }

        /// <summary>
        /// Aynı isteğin ağ tekrarı veya çift tıklama ile mükerrer gönderilmesini
        /// engelleyen istemci anahtarı. Header'dan okunur, gövdede beklenmez.
        /// </summary>
        [JsonIgnore]
        public string? IdempotencyKey { get; set; }
    }
}
