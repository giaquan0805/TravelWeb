using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TravelWeb.Models
{
    [Table("Rooms")]
    public class Room
    {
        [Key]
        public int RoomId { get; set; }

        public int HotelId { get; set; }
        [ForeignKey("HotelId")]
        public Hotel? Hotel { get; set; }

        [Required, StringLength(100)]
        public string RoomType { get; set; } = string.Empty; 

        [StringLength(200)]
        public string? RoomName { get; set; }

        public string? Description { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal PricePerNight { get; set; }

        public int MaxOccupancy { get; set; } = 2;

        public int Quantity { get; set; } = 1; 

        [StringLength(500)]
        public string? ThumbnailUrl { get; set; }

        public string? Amenities { get; set; } 

        [StringLength(20)]
        public string Status { get; set; } = "active";

        [NotMapped]
        public bool IsAvailable => Status == "active";
    }
}
