using Rezervise.Application.Common.DTOs;
using Rezervise.Application.Common.Results;
using Rezervise.Domain.Enums;
using Rezervise.Domain.ValueObjects;
using MediatR;

namespace Rezervise.Application.Features.Businesses.Commands.CreateBusiness
{
    public class CreateBusinessCommand : IRequest<Result<Guid>>
    {
        public string Name { get; set; }
        public string? Description { get; set; }
        public EnumBusinessType BusinessType { get; set; }
        public Address Address { get; set; }
        public PhoneNumber PhoneNumber { get; set; }
        public Email Email { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? LogoUrl { get; set; }
        public Guid OwnerId { get; set; }

        /// <summary>
        /// Seçilen işletme kategorisi (opsiyonel). Gönderilmezse işletme tipine
        /// karşılık gelen kök kategori otomatik atanır.
        /// </summary>
        public Guid? CategoryId { get; set; }

        /// <summary>
        /// İşletme oluşturulurken seçilen abonelik paketi. Verilirse paket
        /// için deneme aboneliği başlatılır ve personel limiti bu paketten
        /// uygulanır.
        /// </summary>
        public Guid? PlanId { get; set; }

        /// <summary>
        /// İşletme oluşturma sırasında tanımlanan genel çalışma saatleri (opsiyonel).
        /// </summary>
        public List<WorkingHourInput>? WorkingHours { get; set; }

        /// <summary>
        /// Sahibin (işletmeyi oluşturan kullanıcı) çalışma saatlerinin, işletmenin
        /// genel çalışma saatleriyle aynı olup olmayacağı. null/true = işletme
        /// saatleri sahibin çalışma saati olarak da kaydedilir; false = sahip için
        /// çalışma saati oluşturulmaz.
        /// </summary>
        public bool? OwnerWorksWithBusinessHours { get; set; }
    }
}
