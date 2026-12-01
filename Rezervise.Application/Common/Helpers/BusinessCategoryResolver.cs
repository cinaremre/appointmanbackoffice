using Rezervise.Domain.Entities;
using Rezervise.Domain.Enums;

namespace Rezervise.Application.Common.Helpers
{
    /// <summary>
    /// İşletme kategorisi filtresini çözer. İstemci kök kategori gönderse bile
    /// alt kategorilerdeki ve kategori atanmamış (eski) işletmeler
    /// <see cref="Business.BusinessType"/> üzerinden eşleştirilir.
    /// </summary>
    public static class BusinessCategoryResolver
    {
        /// <summary>
        /// Kategori kimliğini, alt kategori kimlikleri ve kategoriye karşılık gelen
        /// işletme tipiyle çözer. Kategori bulunamazsa boş kimlik listesi döner.
        /// </summary>
        public static (IReadOnlyList<Guid> CategoryIds, EnumBusinessType? BusinessType) Resolve(
            Guid categoryId,
            IReadOnlyCollection<BusinessCategory> categories)
        {
            var category = categories.FirstOrDefault(c => c.Id == categoryId);
            if (category is null)
                return (Array.Empty<Guid>(), null);

            var ids = new List<Guid> { categoryId };
            var queue = new Queue<Guid>();
            queue.Enqueue(categoryId);

            while (queue.Count > 0)
            {
                var parentId = queue.Dequeue();
                foreach (var child in categories.Where(c => c.ParentCategoryId == parentId))
                {
                    if (ids.Contains(child.Id))
                        continue;

                    ids.Add(child.Id);
                    queue.Enqueue(child.Id);
                }
            }

            return (ids, category.CorrespondingBusinessType);
        }
    }
}
