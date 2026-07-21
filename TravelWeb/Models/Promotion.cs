using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TravelWeb.Models
{
    [Table("Promotions")]
    public class Promotion
    {
        [Key]
        public int PromotionId { get; set; }

        [Required, StringLength(50)]
        public string Code { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        [Range(0, 100)]
        public decimal DiscountPercent { get; set; } = 0;

        [Column(TypeName = "decimal(12,2)")]
        [Range(0, 999999999)]
        public decimal DiscountAmount { get; set; } = 0;

        [Column(TypeName = "decimal(12,2)")]
        [Range(0, 999999999)]
        public decimal MinOrderAmount { get; set; } = 0;

        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }

        public int? UsageLimit { get; set; }
        public int UsedCount { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [NotMapped]
        public bool IsValidNow
        {
            get
            {
                var today = DateTime.Today;
                return IsActive
                    && (!StartDate.HasValue || StartDate.Value.Date <= today)
                    && (!EndDate.HasValue || EndDate.Value.Date >= today)
                    && (!UsageLimit.HasValue || UsedCount < UsageLimit.Value);
            }
        }
    }
}
