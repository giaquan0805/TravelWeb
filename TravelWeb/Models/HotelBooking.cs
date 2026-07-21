using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TravelWeb.Models
{
    [Table("HotelBookings")]
    public class HotelBooking
    {
        [Key]
        public int HotelBookingId { get; set; }

        [StringLength(20)]
        public string? BookingCode { get; set; }

        public int UserId { get; set; }
        [ForeignKey("UserId")]
        public User? User { get; set; }

        public int HotelId { get; set; }
        [ForeignKey("HotelId")]
        public Hotel? Hotel { get; set; }

        public int RoomId { get; set; }
        [ForeignKey("RoomId")]
        public Room? Room { get; set; }

        public DateTime CheckIn { get; set; }
        public DateTime CheckOut { get; set; }

        [NotMapped]
        public int Nights => (CheckOut - CheckIn).Days > 0 ? (CheckOut - CheckIn).Days : 1;

        public int NumGuests { get; set; } = 1;
        public int NumRooms { get; set; } = 1;

        [Column(TypeName = "decimal(12,2)")]
        public decimal PricePerNight { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal FinalAmount { get; set; }

        [StringLength(50)]
        public string? CouponCode { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal DiscountAmount { get; set; } = 0;

        [Required, StringLength(100)]
        public string ContactName { get; set; } = string.Empty;

        [Required, StringLength(20)]
        public string ContactPhone { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string ContactEmail { get; set; } = string.Empty;

        public string? SpecialRequests { get; set; }

        [StringLength(20)]
        public string BookingStatus { get; set; } = "pending";

        [StringLength(20)]
        public string PaymentStatus { get; set; } = "unpaid";

        [StringLength(50)]
        public string? PaymentMethod { get; set; }

        public DateTime BookedAt { get; set; } = DateTime.Now;
    }
}
