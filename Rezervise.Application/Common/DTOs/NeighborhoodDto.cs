namespace Rezervise.Application.Common.DTOs
{
    public class NeighborhoodDto
    {
        public int Id { get; set; }
        public string Name { get; set; }

        /// <summary>Bağlı olduğu ilçe.</summary>
        public int DistrictId { get; set; }

        /// <summary>
        /// Bağlı olduğu semt (locality). Semt zorunlu değildir; semti olmayan
        /// mahalleler için null döner.
        /// </summary>
        public int? LocalityId { get; set; }

        public bool IsActive { get; set; }
    }
}
