using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TravelWeb.Models
{
    [Table("Hotels")]
    public class Hotel
    {
        [Key]
        public int HotelId { get; set; }

        [Required, StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Slug { get; set; }

        public int DestinationId { get; set; }
        [ForeignKey("DestinationId")]
        public Destination? Destination { get; set; }

        [StringLength(300)]
        public string? Address { get; set; }

        [StringLength(20)]
        public string? Phone { get; set; }

        [StringLength(100)]
        public string? Email { get; set; }

        [StringLength(200)]
        public string? Website { get; set; }

        public string? Description { get; set; }

        public string? Amenities { get; set; } // Wifi, Hồ bơi, Spa...

        [Range(1, 5)]
        public int StarRating { get; set; } = 3;

        [Column(TypeName = "decimal(3,2)")]
        public decimal RatingAvg { get; set; } = 0;

        [StringLength(500)]
        public string? ThumbnailUrl { get; set; }

        public string? ImageUrls { get; set; } // JSON array of image URLs

        [StringLength(20)]
        public string Status { get; set; } = "active";

        public bool IsFeatured { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation
        public ICollection<Room>? Rooms { get; set; }
        public ICollection<HotelBooking>? HotelBookings { get; set; }
    }
}
